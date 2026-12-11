using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Premios.Servicios;

/// <summary>
/// Qué es cada premio (tipo y descripción). Lo deja SCRIPTS en <c>&lt;raíz de Premios&gt;/.premios-info.json</c>:
/// <c>{"Óscar": {"tipo": "premio", "descripcion": "…"}, …}</c>. Se relee si cambia el fichero.
/// </summary>
public sealed class InfoPremios
{
    /// <summary>Nombre del fichero dentro de la raíz de la biblioteca Premios.</summary>
    public const string Fichero = ".premios-info.json";

    private readonly ServicioPremios _premios;
    private readonly ILogger<InfoPremios> _log;
    private (DateTime Fecha, long Tamano, Dictionary<string, (string? Tipo, string? Descripcion)> Datos)? _estado;

    /// <summary>
    /// Initializes a new instance of the <see cref="InfoPremios"/> class.
    /// </summary>
    /// <param name="premios">Servicio de premios (raíz de la biblioteca).</param>
    /// <param name="log">Registro.</param>
    public InfoPremios(ServicioPremios premios, ILogger<InfoPremios> log)
    {
        _premios = premios;
        _log = log;
    }

    /// <summary>Tipo y descripción de un premio (nulos si no se sabe).</summary>
    /// <param name="premio">Nombre del premio.</param>
    /// <returns>Tipo y descripción.</returns>
    public (string? Tipo, string? Descripcion) De(string premio)
    {
        Dictionary<string, (string? Tipo, string? Descripcion)>? datos = Cargar();
        return datos is not null && datos.TryGetValue(premio, out var d) ? d : (null, null);
    }

    /// <summary>Interpreta el contenido del fichero.</summary>
    /// <param name="json">Contenido.</param>
    /// <returns>Premio → (tipo, descripción).</returns>
    internal static Dictionary<string, (string? Tipo, string? Descripcion)> Interpretar(string json)
    {
        var res = new Dictionary<string, (string? Tipo, string? Descripcion)>(StringComparer.Ordinal);
        using JsonDocument doc = JsonDocument.Parse(json);
        foreach (JsonProperty p in doc.RootElement.EnumerateObject())
        {
            if (p.Value.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            string? Leer(string nombre) => p.Value.TryGetProperty(nombre, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            res[p.Name] = (Leer("tipo"), Leer("descripcion"));
        }

        return res;
    }

    private Dictionary<string, (string? Tipo, string? Descripcion)>? Cargar()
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

        var e = _estado;
        if (e is not null && e.Value.Fecha == fi.LastWriteTimeUtc && e.Value.Tamano == fi.Length)
        {
            return e.Value.Datos;
        }

        try
        {
            var datos = Interpretar(File.ReadAllText(fi.FullName));
            _estado = (fi.LastWriteTimeUtc, fi.Length, datos);
            return datos;
        }
        catch (IOException ex)
        {
            _log.NfoIlegible(ex, fi.FullName);
        }
        catch (JsonException ex)
        {
            _log.NfoIlegible(ex, fi.FullName);
        }

        return e?.Datos;
    }
}
