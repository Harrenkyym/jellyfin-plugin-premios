using System;
using System.Collections.Generic;
using System.Globalization;
using Jellyfin.Plugin.Premios.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.Premios;

/// <summary>
/// Plugin «Premios»: lee el bloque &lt;premios&gt; de los .nfo y lo muestra en Jellyfin web.
/// </summary>
public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    /// <summary>Identificador fijo del plugin (no cambiar nunca: lo usa el repositorio de plugins).</summary>
    public const string IdPlugin = "2e4fb0b1-cc53-4cbc-b29b-2e263f158a3b";

    /// <summary>
    /// Initializes a new instance of the <see cref="Plugin"/> class.
    /// </summary>
    /// <param name="applicationPaths">Rutas de la aplicación.</param>
    /// <param name="xmlSerializer">Serializador XML.</param>
    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
    }

    /// <summary>Gets la instancia actual del plugin.</summary>
    public static Plugin? Instance { get; private set; }

    /// <inheritdoc />
    public override string Name => "Premios";

    /// <inheritdoc />
    public override Guid Id => Guid.Parse(IdPlugin);

    /// <inheritdoc />
    public override string Description =>
        "Premios y nominaciones en la ficha de cada película o serie, enlazados a su colección, "
        + "y banda «GANADORA» dentro de la colección de cada categoría.";

    /// <inheritdoc />
    public IEnumerable<PluginPageInfo> GetPages()
    {
        yield return new PluginPageInfo
        {
            Name = Name,
            EmbeddedResourcePath = string.Format(CultureInfo.InvariantCulture, "{0}.Configuration.configPage.html", GetType().Namespace)
        };
    }
}
