using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Jellyfin.Plugin.Premios.Modelo;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Premios.Servicios;

/// <summary>
/// Premios de cada elemento (leídos de su .nfo, con caché por fecha y tamaño del fichero) y su enlace
/// con las colecciones de la biblioteca Premios.
/// </summary>
public sealed class ServicioPremios
{
    private static readonly TimeSpan VidaRaiz = TimeSpan.FromMinutes(2);

    private readonly ILibraryManager _biblioteca;
    private readonly ILogger<ServicioPremios> _log;
    private readonly ConcurrentDictionary<string, EntradaCache> _cache = new(StringComparer.Ordinal);
    private EstadoRaiz _raiz = new(null, string.Empty, DateTime.MinValue);

    /// <summary>
    /// Initializes a new instance of the <see cref="ServicioPremios"/> class.
    /// </summary>
    /// <param name="biblioteca">Gestor de la biblioteca de Jellyfin.</param>
    /// <param name="log">Registro.</param>
    public ServicioPremios(ILibraryManager biblioteca, ILogger<ServicioPremios> log)
    {
        _biblioteca = biblioteca;
        _log = log;
    }

    /// <summary>Indica si el tipo de elemento puede llevar premios (películas y series).</summary>
    /// <param name="item">Elemento.</param>
    /// <returns>true si puede llevarlos.</returns>
    public static bool AdmitePremios(BaseItem item) => item is Movie || item is Series;

    /// <summary>Premios del .nfo del elemento (vacío si no tiene).</summary>
    /// <param name="item">Película o serie.</param>
    /// <returns>Premios en el orden del .nfo.</returns>
    public IReadOnlyList<Premio> PremiosDe(BaseItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (!AdmitePremios(item) || string.IsNullOrEmpty(item.Path))
        {
            return Array.Empty<Premio>();
        }

        foreach (string ruta in NfoPremios.Candidatos(item.Path, item is Series))
        {
            var fi = new FileInfo(ruta);
            if (!fi.Exists)
            {
                continue;
            }

            if (_cache.TryGetValue(ruta, out EntradaCache? e) && e.Fecha == fi.LastWriteTimeUtc && e.Tamano == fi.Length)
            {
                return e.Premios;
            }

            IReadOnlyList<Premio> premios;
            try
            {
                premios = NfoPremios.Leer(File.ReadAllText(ruta, Encoding.UTF8));
            }
            catch (IOException ex)
            {
                _log.LogWarning(ex, "No se pudo leer {Ruta}", ruta);
                return Array.Empty<Premio>();
            }
            catch (UnauthorizedAccessException ex)
            {
                _log.LogWarning(ex, "Sin permiso para leer {Ruta}", ruta);
                return Array.Empty<Premio>();
            }

            _cache[ruta] = new EntradaCache(fi.LastWriteTimeUtc, fi.Length, premios);
            return premios;
        }

        return Array.Empty<Premio>();
    }

    /// <summary>Carpeta raíz de la biblioteca de premios (según la configuración), o null si no existe.</summary>
    /// <returns>Ruta absoluta.</returns>
    public string? RaizPremios()
    {
        string nombre = Plugin.Instance?.Configuration.BibliotecaPremios ?? "Premios";
        EstadoRaiz actual = _raiz;
        if (actual.Caduca > DateTime.UtcNow && actual.Nombre == nombre)
        {
            return actual.Raiz;
        }

        string? raiz = _biblioteca.GetVirtualFolders()
            .FirstOrDefault(v => string.Equals(v.Name, nombre, StringComparison.OrdinalIgnoreCase))
            ?.Locations?.FirstOrDefault();
        raiz = raiz?.TrimEnd('/', '\\');
        if (raiz is null)
        {
            _log.LogWarning("No hay ninguna biblioteca llamada «{Nombre}»: los premios no se podrán enlazar", nombre);
        }

        _raiz = new EstadoRaiz(raiz, nombre, DateTime.UtcNow + VidaRaiz);
        return raiz;
    }

    /// <summary>Elemento de Jellyfin (colección o carpeta) de una ruta relativa de la biblioteca Premios.</summary>
    /// <param name="carpeta">Ruta relativa normalizada («Óscar/Óscar 2024/Mejor película»).</param>
    /// <returns>Elemento o null.</returns>
    public BaseItem? Resolver(string? carpeta)
    {
        string? raiz = RaizPremios();
        if (raiz is null || string.IsNullOrEmpty(carpeta))
        {
            return null;
        }

        string ruta = Path.Combine(raiz, Path.Combine(carpeta.Split('/')));
        return _biblioteca.FindByPath(ruta, true)
            ?? _biblioteca.FindByPath(ruta.Normalize(NormalizationForm.FormD), true);
    }

    /// <summary>Ruta relativa de un elemento dentro de la biblioteca Premios, o null si no está en ella.</summary>
    /// <param name="item">Colección o carpeta.</param>
    /// <returns>Ruta relativa normalizada.</returns>
    public string? CarpetaRelativa(BaseItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        string? raiz = RaizPremios();
        string? ruta = item.Path;
        if (raiz is null || string.IsNullOrEmpty(ruta))
        {
            return null;
        }

        string r = raiz.Normalize(NormalizationForm.FormC);
        string p = ruta.Normalize(NormalizationForm.FormC);
        if (!p.StartsWith(r + "/", StringComparison.Ordinal) && !p.StartsWith(r + "\\", StringComparison.Ordinal))
        {
            return null;
        }

        return NfoPremios.NormalizarCarpeta(p[(r.Length + 1)..]);
    }

    /// <summary>
    /// Elementos de una colección de categoría que la ganaron (según su propio .nfo).
    /// </summary>
    /// <param name="coleccion">Colección de la biblioteca Premios.</param>
    /// <param name="visible">Filtro de visibilidad para el usuario.</param>
    /// <returns>Ganadoras en el orden de la colección.</returns>
    public IReadOnlyList<BaseItem> Ganadoras(BoxSet coleccion, Func<BaseItem, bool> visible)
    {
        ArgumentNullException.ThrowIfNull(coleccion);
        ArgumentNullException.ThrowIfNull(visible);
        string? carpeta = CarpetaRelativa(coleccion);
        if (carpeta is null)
        {
            return Array.Empty<BaseItem>();
        }

        return coleccion.GetLinkedChildren()
            .Where(i => PremiosDe(i).Any(p => p.Ganadora && string.Equals(p.Carpeta, carpeta, StringComparison.Ordinal)))
            .Where(visible)
            .ToList();
    }

    private sealed record EntradaCache(DateTime Fecha, long Tamano, IReadOnlyList<Premio> Premios);

    private sealed record EstadoRaiz(string? Raiz, string Nombre, DateTime Caduca);
}
