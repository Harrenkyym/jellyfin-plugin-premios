using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.Premios.Configuration;

/// <summary>
/// Configuración del plugin.
/// </summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>Gets or sets el nombre de la biblioteca de Jellyfin donde están las colecciones de premios.</summary>
    public string BibliotecaPremios { get; set; } = "Premios";

    /// <summary>Gets or sets a value indicating whether se muestra el bloque de premios en la ficha (web).</summary>
    public bool MostrarBloqueFicha { get; set; } = true;

    /// <summary>Gets or sets el título del bloque de la ficha.</summary>
    public string TituloBloque { get; set; } = "Premios y nominaciones";

    /// <summary>Gets or sets a value indicating whether se pinta la banda en la ganadora dentro de su colección (web).</summary>
    public bool MostrarBanda { get; set; } = true;

    /// <summary>Gets or sets el texto de la banda.</summary>
    public string TextoBanda { get; set; } = "GANADORA";
}
