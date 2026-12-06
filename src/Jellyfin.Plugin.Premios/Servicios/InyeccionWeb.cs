using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Premios.Modelo;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json.Linq;

namespace Jellyfin.Plugin.Premios.Servicios;

/// <summary>
/// Al arrancar Jellyfin, pide al plugin File Transformation que añada el script y los estilos del plugin
/// al index.html que sirve Jellyfin web. No modifica ningún fichero: File Transformation intercepta la respuesta.
/// Es el mismo mecanismo que usan Plugin Pages, Home Screen Sections o JavaScript Injector.
/// </summary>
public class InyeccionWeb : IScheduledTask
{
    /// <summary>Id de nuestra transformación en File Transformation (fijo).</summary>
    public const string IdTransformacion = "100816be-4753-4733-b1fd-a58e05cea917";

    /// <summary>
    /// Clave del fichero que se transforma. Es la misma que usan Plugin Pages, Home Screen Sections, etc.:
    /// File Transformation agrupa por clave exacta y, si existe «index.html», ignora las demás claves (regex).
    /// Como regex también casa con algunos chunks; <see cref="TransformarIndex"/> los devuelve intactos.
    /// </summary>
    public const string PatronIndex = "index.html";

    private const string Marca = "Premios/premios.js";

    private readonly ILogger<InyeccionWeb> _log;

    /// <summary>
    /// Initializes a new instance of the <see cref="InyeccionWeb"/> class.
    /// </summary>
    /// <param name="log">Registro.</param>
    public InyeccionWeb(ILogger<InyeccionWeb> log)
    {
        _log = log;
    }

    /// <inheritdoc />
    public string Name => "Premios: integración con Jellyfin web";

    /// <inheritdoc />
    public string Key => "Jellyfin.Plugin.Premios.InyeccionWeb";

    /// <inheritdoc />
    public string Description => "Registra en File Transformation el script de premios para Jellyfin web. Se ejecuta solo al arrancar.";

    /// <inheritdoc />
    public string Category => "Premios";

    /// <summary>
    /// Transformación de index.html: añade el CSS y el script del plugin (rutas relativas a /web/, válidas con cualquier BaseUrl).
    /// La invoca File Transformation por reflexión.
    /// </summary>
    /// <param name="payload">Contenido actual del fichero.</param>
    /// <returns>Contenido transformado.</returns>
    public static string TransformarIndex(PayloadParche payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        string html = payload.Contents ?? string.Empty;
        if (html.Contains(Marca, StringComparison.Ordinal))
        {
            return html;
        }

        string v = Uri.EscapeDataString(Plugin.Instance?.Version.ToString() ?? "0");
        string etiquetas =
            $"<link rel=\"stylesheet\" href=\"../Premios/premios.css?v={v}\">"
            + $"<script plugin=\"Premios\" src=\"../{Marca}?v={v}\" defer></script>";

        int i = html.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
        // Sin </body> no es el index.html de Jellyfin web: se devuelve intacto.
        return i < 0 ? html : html.Insert(i, etiquetas);
    }

    /// <inheritdoc />
    public Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        Assembly? ft = AssemblyLoadContext.All
            .SelectMany(c => c.Assemblies)
            .FirstOrDefault(a => a.FullName?.Contains(".FileTransformation", StringComparison.Ordinal) ?? false);
        MethodInfo? registrar = ft?.GetType("Jellyfin.Plugin.FileTransformation.PluginInterface")?.GetMethod("RegisterTransformation");
        if (registrar is null)
        {
            _log.SinFileTransformation();
            return Task.CompletedTask;
        }

        var payload = new JObject
        {
            { "id", IdTransformacion },
            { "fileNamePattern", PatronIndex },
            { "callbackAssembly", typeof(InyeccionWeb).Assembly.FullName },
            { "callbackClass", typeof(InyeccionWeb).FullName },
            { "callbackMethod", nameof(TransformarIndex) },
        };
        registrar.Invoke(null, new object?[] { payload });
        _log.ScriptRegistrado();
        progress?.Report(100);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
    {
        yield return new TaskTriggerInfo { Type = TaskTriggerInfoType.StartupTrigger };
    }
}
