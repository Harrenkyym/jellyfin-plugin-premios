using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.Premios.Servicios;

/// <summary>
/// Registra los servicios del plugin en el contenedor de Jellyfin.
/// </summary>
public class RegistroServicios : IPluginServiceRegistrator
{
    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<ServicioPremios>();
        serviceCollection.AddSingleton<PremiosPersonas>();
        serviceCollection.AddSingleton<IndicePremios>();
        serviceCollection.AddSingleton<InfoPremios>();
        serviceCollection.AddHostedService<PrecalentarIndice>();
    }
}
