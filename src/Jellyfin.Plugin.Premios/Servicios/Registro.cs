using System;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Premios.Servicios;

/// <summary>
/// Mensajes de registro del plugin (generados en compilación).
/// </summary>
internal static partial class Registro
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "Premios: no se pudo leer {Ruta}")]
    public static partial void NfoIlegible(this ILogger log, Exception ex, string ruta);

    [LoggerMessage(EventId = 2, Level = LogLevel.Warning, Message = "Premios: no hay ninguna biblioteca llamada «{Nombre}»; los premios no se podrán enlazar")]
    public static partial void SinBiblioteca(this ILogger log, string nombre);

    [LoggerMessage(EventId = 3, Level = LogLevel.Warning, Message = "Premios: no está instalado File Transformation. La API funciona, pero Jellyfin web no mostrará los premios. Instálalo desde https://www.iamparadox.dev/jellyfin/plugins/manifest.json")]
    public static partial void SinFileTransformation(this ILogger log);

    [LoggerMessage(EventId = 4, Level = LogLevel.Information, Message = "Premios: script registrado en File Transformation")]
    public static partial void ScriptRegistrado(this ILogger log);

    [LoggerMessage(EventId = 5, Level = LogLevel.Information, Message = "Premios: índice con {Premios} premios y {Ediciones} ediciones de {Titulos} títulos en {Ms} ms")]
    public static partial void IndiceConstruido(this ILogger log, int premios, int ediciones, int titulos, long ms);

    [LoggerMessage(EventId = 6, Level = LogLevel.Warning, Message = "Premios: no se pudo construir el índice; se reintentará")]
    public static partial void IndiceFallido(this ILogger log, Exception ex);
}
