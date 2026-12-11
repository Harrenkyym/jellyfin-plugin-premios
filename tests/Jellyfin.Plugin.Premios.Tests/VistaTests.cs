using Jellyfin.Plugin.Premios.Servicios;
using Xunit;

namespace Jellyfin.Plugin.Premios.Tests;

public class VistaTests
{
    [Fact]
    public void Ordena_los_premios_grandes_primero()
    {
        Assert.True(OrdenPremios.Rango("Óscar") < OrdenPremios.Rango("Goya"));
        Assert.True(OrdenPremios.Rango("Goya") < OrdenPremios.Rango("Feroz"));
        Assert.Equal(OrdenPremios.Rango("Feroz"), OrdenPremios.Rango("Forqué"));
    }

    [Fact]
    public void Lee_el_tipo_y_la_descripcion_de_cada_premio()
    {
        var info = InfoPremios.Interpretar("""
            {"_nota": "texto", "Óscar": {"tipo": "premio", "descripcion": "Los premios de la Academia."}, "AFI": {"tipo": "lista"}}
            """);

        Assert.Equal(("premio", "Los premios de la Academia."), info["Óscar"]);
        Assert.Equal(("lista", (string?)null), info["AFI"]);
        Assert.False(info.ContainsKey("_nota"));
    }
}
