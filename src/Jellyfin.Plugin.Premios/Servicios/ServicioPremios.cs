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
                _log.NfoIlegible(ex, ruta);
                return Array.Empty<Premio>();
            }
            catch (UnauthorizedAccessException ex)
            {
                _log.NfoIlegible(ex, ruta);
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
            _log.SinBiblioteca(nombre);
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

    /// <summary>Indica si una ruta relativa de la biblioteca Premios es una edición («Óscar/Óscar 2025»).</summary>
    /// <param name="carpeta">Ruta relativa normalizada.</param>
    /// <returns>true si tiene exactamente dos niveles (premio y edición).</returns>
    public static bool EsEdicion(string? carpeta) => carpeta is not null && carpeta.Split('/').Length == 2;

    /// <summary>
    /// Indica si una categoría no es un premio sino la presencia en una lista (las 10 películas del año del AFI y
    /// similares): no tiene ganadoras ni nominadas.
    /// </summary>
    /// <param name="categoria">Categoría.</param>
    /// <returns>true si es una lista.</returns>
    public static bool EsLista(string? categoria) => categoria is not null
        && System.Text.RegularExpressions.Regex.IsMatch(
            categoria,
            @"^\s*(mejores pel[ií]culas del a[nñ]o|top\s*\d+|lista\b)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>Indica si un premio del .nfo pertenece a la colección de esa ruta (su categoría o su edición).</summary>
    /// <param name="premio">Premio del .nfo.</param>
    /// <param name="carpeta">Ruta relativa de la colección.</param>
    /// <returns>true si le corresponde.</returns>
    public static bool Corresponde(Premio premio, string carpeta)
    {
        ArgumentNullException.ThrowIfNull(premio);
        ArgumentNullException.ThrowIfNull(carpeta);
        if (premio.Carpeta is null)
        {
            return false;
        }

        return EsEdicion(carpeta)
            ? premio.Carpeta.StartsWith(carpeta + "/", StringComparison.Ordinal)
            : string.Equals(premio.Carpeta, carpeta, StringComparison.Ordinal);
    }

    /// <summary>
    /// Elementos de una colección de la biblioteca Premios que ganaron algo en ella (según su propio .nfo):
    /// la categoría, si es una colección de categoría, o cualquier categoría, si es la de una edición.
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
            .Where(i => PremiosDe(i).Any(p => p.Ganadora && !EsLista(p.Categoria) && Corresponde(p, carpeta)))
            .Where(visible)
            .ToList();
    }

    /// <summary>
    /// Candidaturas de cada elemento de la colección de una edición: qué categorías ganó y a cuáles estuvo nominado.
    /// </summary>
    /// <param name="coleccion">Colección de la edición.</param>
    /// <param name="visible">Filtro de visibilidad para el usuario.</param>
    /// <returns>Elementos con sus premios de esa edición, en el orden de la colección; vacío si no es una edición.</returns>
    public IReadOnlyList<CandidaturasDe> Candidaturas(BoxSet coleccion, Func<BaseItem, bool> visible)
    {
        ArgumentNullException.ThrowIfNull(coleccion);
        ArgumentNullException.ThrowIfNull(visible);
        string? carpeta = CarpetaRelativa(coleccion);
        if (carpeta is null || !EsEdicion(carpeta))
        {
            return Array.Empty<CandidaturasDe>();
        }

        return coleccion.GetLinkedChildren()
            .Where(visible)
            .Select(i => new CandidaturasDe(i, PremiosDe(i).Where(p => Corresponde(p, carpeta)).ToList()))
            .ToList();
    }

    private sealed record EntradaCache(DateTime Fecha, long Tamano, IReadOnlyList<Premio> Premios);

    private sealed record EstadoRaiz(string? Raiz, string Nombre, DateTime Caduca);
}
