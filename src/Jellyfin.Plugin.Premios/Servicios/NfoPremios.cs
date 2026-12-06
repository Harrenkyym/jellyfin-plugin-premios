using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml;
using Jellyfin.Plugin.Premios.Modelo;

namespace Jellyfin.Plugin.Premios.Servicios;

/// <summary>
/// Lectura del bloque &lt;premios&gt; de un .nfo. Sin dependencias de Jellyfin (se prueba aparte).
/// </summary>
public static partial class NfoPremios
{
    private static readonly XmlReaderSettings Ajustes = new()
    {
        DtdProcessing = DtdProcessing.Ignore,
        XmlResolver = null,
        IgnoreComments = true,
        IgnoreWhitespace = true,
        CheckCharacters = false,
    };

    /// <summary>
    /// Lee los premios de un .nfo completo. Si el XML está mal formado (Jellyfin tolera .nfo imperfectos),
    /// intenta leer solo el bloque &lt;premios&gt;.
    /// </summary>
    /// <param name="contenido">Texto del .nfo.</param>
    /// <returns>Premios en el orden del fichero (vacío si no hay bloque).</returns>
    public static IReadOnlyList<Premio> Leer(string contenido)
    {
        ArgumentNullException.ThrowIfNull(contenido);
        if (contenido.IndexOf("<premios", StringComparison.Ordinal) < 0)
        {
            return Array.Empty<Premio>();
        }

        try
        {
            return LeerXml(contenido, soloBloque: false);
        }
        catch (XmlException)
        {
            Match m = BloqueRegex().Match(contenido);
            if (!m.Success)
            {
                return Array.Empty<Premio>();
            }

            try
            {
                return LeerXml(m.Value, soloBloque: true);
            }
            catch (XmlException)
            {
                return Array.Empty<Premio>();
            }
        }
    }

    private static List<Premio> LeerXml(string xml, bool soloBloque)
    {
        var res = new List<Premio>();
        using var lector = XmlReader.Create(new StringReader(xml), Ajustes);
        bool dentro = false;
        int nivelBloque = -1;
        while (lector.Read())
        {
            if (lector.NodeType == XmlNodeType.Element && lector.LocalName == "premios"
                && (soloBloque || lector.Depth == 1))
            {
                dentro = !lector.IsEmptyElement;
                nivelBloque = lector.Depth;
                continue;
            }

            if (!dentro)
            {
                continue;
            }

            if (lector.NodeType == XmlNodeType.EndElement && lector.Depth == nivelBloque)
            {
                dentro = false;
                continue;
            }

            if (lector.NodeType == XmlNodeType.Element && lector.LocalName == "premio" && lector.Depth == nivelBloque + 1)
            {
                string? nombre = Limpio(lector.GetAttribute("nombre"));
                string? categoria = Limpio(lector.GetAttribute("categoria"));
                if (nombre is null || categoria is null)
                {
                    continue;
                }

                res.Add(new Premio(
                    nombre,
                    Limpio(lector.GetAttribute("edicion")) ?? string.Empty,
                    categoria,
                    Limpio(lector.GetAttribute("resultado"))?.ToLowerInvariant() ?? "nominada",
                    NormalizarCarpeta(lector.GetAttribute("carpeta"))));
            }
        }

        return res;
    }

    /// <summary>Normaliza una ruta relativa de carpeta: separador «/», sin barras sobrantes ni «..».</summary>
    /// <param name="carpeta">Ruta tal como viene.</param>
    /// <returns>Ruta normalizada o null si no vale.</returns>
    public static string? NormalizarCarpeta(string? carpeta)
    {
        if (string.IsNullOrWhiteSpace(carpeta))
        {
            return null;
        }

        string[] partes = carpeta.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (string p in partes)
        {
            if (p == "." || p == "..")
            {
                return null;
            }
        }

        return partes.Length == 0 ? null : string.Join('/', partes).Normalize(System.Text.NormalizationForm.FormC);
    }

    /// <summary>
    /// Posibles .nfo de un elemento, en el orden en que los busca Jellyfin.
    /// </summary>
    /// <param name="ruta">Ruta del elemento (fichero de vídeo o carpeta).</param>
    /// <param name="esSerie">Si es una serie (usa tvshow.nfo).</param>
    /// <returns>Rutas candidatas.</returns>
    public static IEnumerable<string> Candidatos(string ruta, bool esSerie)
    {
        if (string.IsNullOrEmpty(ruta))
        {
            yield break;
        }

        if (esSerie)
        {
            yield return Path.Combine(ruta, "tvshow.nfo");
            yield break;
        }

        if (Directory.Exists(ruta))
        {
            // Película en carpeta (DVD/Blu-ray): movie.nfo o <carpeta>.nfo dentro.
            yield return Path.Combine(ruta, "movie.nfo");
            yield return Path.Combine(ruta, Path.GetFileName(ruta.TrimEnd(Path.DirectorySeparatorChar)) + ".nfo");
            yield return Path.Combine(ruta, "VIDEO_TS", "VIDEO_TS.nfo");
            yield break;
        }

        yield return Path.ChangeExtension(ruta, ".nfo");
        string? dir = Path.GetDirectoryName(ruta);
        if (dir is not null)
        {
            yield return Path.Combine(dir, "movie.nfo");
        }
    }

    private static string? Limpio(string? s)
    {
        if (string.IsNullOrWhiteSpace(s))
        {
            return null;
        }

        return s.Trim().Normalize(System.Text.NormalizationForm.FormC);
    }

    [GeneratedRegex(@"<premios\b[^>]*>.*?</premios>", RegexOptions.Singleline | RegexOptions.CultureInvariant, 2000)]
    private static partial Regex BloqueRegex();
}
