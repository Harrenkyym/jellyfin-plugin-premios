using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Premios.Servicios;

/// <summary>
/// Premios y nominaciones de cada persona. Los genera la tarea <c>premios_personas</c> de los scripts de la
/// videoteca en <c>&lt;raíz de Premios&gt;/.premios-personas.json</c> (el punto inicial evita que Jellyfin lo escanee).
/// Se lee una vez y se vuelve a leer solo si cambia la fecha o el tamaño del fichero.
/// </summary>
public sealed class PremiosPersonas
{
    /// <summary>Nombre del fichero dentro de la raíz de la biblioteca Premios.</summary>
    public const string Fichero = ".premios-personas.json";

    private static readonly JsonSerializerOptions Opciones = new() { PropertyNameCaseInsensitive = true };

    private readonly ServicioPremios _premios;
    private readonly ILogger<PremiosPersonas> _log;
    private readonly object _cerrojo = new();
    private Estado? _estado;

    /// <summary>
    /// Initializes a new instance of the <see cref="PremiosPersonas"/> class.
    /// </summary>
    /// <param name="premios">Servicio de premios (para la raíz de la biblioteca).</param>
    /// <param name="log">Registro.</param>
    public PremiosPersonas(ServicioPremios premios, ILogger<PremiosPersonas> log)
    {
        _premios = premios;
        _log = log;
    }

    /// <summary>Premios de una persona (vacío si no tiene o no hay fichero).</summary>
    /// <param name="personaId">Id de la persona en Jellyfin.</param>
    /// <returns>Premios en el orden del fichero.</returns>
    public IReadOnlyList<PremioPersona> De(Guid personaId)
    {
        Estado? e = Cargar();
        return e is not null && e.Personas.TryGetValue(personaId.ToString("N"), out List<PremioPersona>? lista)
            ? lista
            : Array.Empty<PremioPersona>();
    }

    /// <summary>Personas que recibieron (o a las que se nominó por) una categoría con una obra concreta.</summary>
    /// <param name="obraId">Película o serie.</param>
    /// <param name="carpeta">Ruta relativa de la categoría («Óscar/Óscar 1961/Mejor actor principal»).</param>
    /// <returns>Ids de persona (vacío si no se sabe).</returns>
    public IReadOnlyList<Guid> PersonasDe(Guid obraId, string? carpeta)
    {
        Estado? e = Cargar();
        return e is not null && carpeta is not null
            && e.PorObra.TryGetValue(ClaveObra(obraId.ToString("N"), carpeta), out List<Guid>? lista)
            ? lista
            : Array.Empty<Guid>();
    }

    /// <summary>Índice inverso: obra y categoría → personas.</summary>
    /// <param name="personas">Premios por id de persona.</param>
    /// <returns>Personas por obra y categoría.</returns>
    internal static Dictionary<string, List<Guid>> IndexarPorObra(Dictionary<string, List<PremioPersona>> personas)
    {
        var res = new Dictionary<string, List<Guid>>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, List<PremioPersona>> kv in personas)
        {
            Guid persona = Guid.Parse(kv.Key);
            foreach (PremioPersona p in kv.Value)
            {
                string? carpeta = NfoPremios.NormalizarCarpeta(p.Carpeta);
                if (!Guid.TryParse(p.ObraId, out Guid obra) || carpeta is null)
                {
                    continue;
                }

                string clave = ClaveObra(obra.ToString("N"), carpeta);
                if (!res.TryGetValue(clave, out List<Guid>? lista))
                {
                    lista = new List<Guid>();
                    res[clave] = lista;
                }

                if (!lista.Contains(persona))
                {
                    lista.Add(persona);
                }
            }
        }

        return res;
    }

    private static string ClaveObra(string obraN, string carpeta) => obraN + "\u0000" + carpeta;

    private Estado? Cargar()
    {
        string? raiz = _premios.RaizPremios();
        if (raiz is null)
        {
            return null;
        }

        var fi = new FileInfo(Path.Combine(raiz, Fichero));
        if (!fi.Exists)
        {
            return null;
        }

        Estado? e = _estado;
        if (e is null || e.Fecha != fi.LastWriteTimeUtc || e.Tamano != fi.Length)
        {
            lock (_cerrojo)
            {
                e = _estado;
                if (e is null || e.Fecha != fi.LastWriteTimeUtc || e.Tamano != fi.Length)
                {
                    e = Leer(fi) ?? e;
                    _estado = e;
                }
            }
        }

        return e;
    }

    /// <summary>Interpreta el contenido del fichero.</summary>
    /// <param name="json">Contenido.</param>
    /// <returns>Premios por id de persona (formato N, minúsculas).</returns>
    internal static Dictionary<string, List<PremioPersona>> Interpretar(string json)
    {
        Contenido? c = JsonSerializer.Deserialize<Contenido>(json, Opciones);
        var res = new Dictionary<string, List<PremioPersona>>(StringComparer.Ordinal);
        if (c?.Personas is null)
        {
            return res;
        }

        foreach (KeyValuePair<string, List<PremioPersona>> kv in c.Personas)
        {
            if (Guid.TryParse(kv.Key, out Guid id) && kv.Value is not null)
            {
                kv.Value.RemoveAll(p => string.IsNullOrEmpty(p.Nombre) || string.IsNullOrEmpty(p.Categoria));
                res[id.ToString("N")] = kv.Value;
            }
        }

        return res;
    }

    private Estado? Leer(FileInfo fi)
    {
        try
        {
            Dictionary<string, List<PremioPersona>> personas = Interpretar(File.ReadAllText(fi.FullName));
            return new Estado(fi.LastWriteTimeUtc, fi.Length, personas, IndexarPorObra(personas));
        }
        catch (IOException ex)
        {
            _log.NfoIlegible(ex, fi.FullName);
        }
        catch (UnauthorizedAccessException ex)
        {
            _log.NfoIlegible(ex, fi.FullName);
        }
        catch (JsonException ex)
        {
            _log.NfoIlegible(ex, fi.FullName);
        }

        return null;
    }

    private sealed record Estado(
        DateTime Fecha,
        long Tamano,
        Dictionary<string, List<PremioPersona>> Personas,
        Dictionary<string, List<Guid>> PorObra);

    private sealed class Contenido
    {
        [JsonPropertyName("Personas")]
        public Dictionary<string, List<PremioPersona>>? Personas { get; set; }
    }
}

/// <summary>Un premio o nominación de una persona, tal como viene en el fichero.</summary>
public sealed class PremioPersona
{
    /// <summary>Gets or sets el premio («Óscar»).</summary>
    public string Nombre { get; set; } = string.Empty;

    /// <summary>Gets or sets la edición («1993»).</summary>
    public string Edicion { get; set; } = string.Empty;

    /// <summary>Gets or sets la categoría.</summary>
    public string Categoria { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether lo ganó.</summary>
    public bool Ganadora { get; set; }

    /// <summary>Gets or sets el título de la obra por la que se le premió o nominó.</summary>
    public string? Obra { get; set; }

    /// <summary>Gets or sets el id de esa obra en Jellyfin (si está en la videoteca).</summary>
    public string? ObraId { get; set; }

    /// <summary>Gets or sets la ruta relativa de la categoría en la biblioteca Premios.</summary>
    public string? Carpeta { get; set; }
}
