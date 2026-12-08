using Jellyfin.Plugin.Premios.Modelo;
using Jellyfin.Plugin.Premios.Servicios;
using Xunit;

namespace Jellyfin.Plugin.Premios.Tests;

public class EdicionTests
{
    [Theory]
    [InlineData("Óscar/Óscar 2025", true)]
    [InlineData("Óscar/Óscar 2025/Mejor película", false)]
    [InlineData("Óscar", false)]
    [InlineData(null, false)]
    public void Reconoce_la_carpeta_de_una_edicion(string? carpeta, bool esperado)
    {
        Assert.Equal(esperado, ServicioPremios.EsEdicion(carpeta));
    }

    [Fact]
    public void Un_premio_corresponde_a_su_edicion_y_a_su_categoria()
    {
        var p = new Premio("Óscar", "2025", "Mejor película", "ganadora", "Óscar/Óscar 2025/Mejor película");

        Assert.True(ServicioPremios.Corresponde(p, "Óscar/Óscar 2025"));
        Assert.True(ServicioPremios.Corresponde(p, "Óscar/Óscar 2025/Mejor película"));
        Assert.False(ServicioPremios.Corresponde(p, "Óscar/Óscar 2025/Mejor dirección"));
        Assert.False(ServicioPremios.Corresponde(p, "Óscar/Óscar 202"));
        Assert.False(ServicioPremios.Corresponde(p, "Goya/Goya 2025"));
    }

    [Fact]
    public void Sin_carpeta_no_corresponde_a_nada()
    {
        var p = new Premio("Goya", "2025", "Mejor película", "nominada", null);

        Assert.False(ServicioPremios.Corresponde(p, "Goya/Goya 2025"));
    }

    [Fact]
    public void Ordena_las_categorias_como_en_la_gala()
    {
        var entrada = new[]
        {
            "Mejor montaje", "Mejor actriz de reparto", "Mejor película de animación", "Mejor guion original",
            "Mejor actor principal", "Mejor película internacional", "Mejor dirección", "Mejor fotografía",
            "Mejor actriz principal", "Mejor película", "Mejor actor de reparto", "Mejor documental",
        };

        Assert.Equal(
            new[]
            {
                "Mejor película", "Mejor dirección", "Mejor actor principal", "Mejor actriz principal",
                "Mejor actor de reparto", "Mejor actriz de reparto", "Mejor guion original",
                "Mejor película internacional", "Mejor película de animación", "Mejor documental",
                "Mejor montaje", "Mejor fotografía",
            },
            OrdenCategorias.Ordenar(entrada));
    }

    [Theory]
    [InlineData("Palma de Oro", 0)]
    [InlineData("León de Oro - Mejor película", 0)]
    [InlineData("Mejor película - Comedia o musical", 1)]
    [InlineData("Mejor dirección novel", 20)]
    [InlineData("Copa Volpi - Mejor actriz", 4)]
    [InlineData("Mejor actor secundario", 5)]
    [InlineData("Mejor película de habla no inglesa", 8)]
    public void Pesa_las_categorias_de_otros_premios(string categoria, int peso)
    {
        Assert.Equal(peso, OrdenCategorias.Peso(categoria));
    }
}
