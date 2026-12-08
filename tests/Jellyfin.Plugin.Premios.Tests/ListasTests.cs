using System.Collections.Generic;
using Jellyfin.Plugin.Premios.Servicios;
using Xunit;

namespace Jellyfin.Plugin.Premios.Tests;

public class ListasTests
{
    [Theory]
    [InlineData("Mejores películas del año", true)]
    [InlineData("Top 10 Television Programs (TV)", true)]
    [InlineData("Top 11 Films", true)]
    [InlineData("Mejor película", false)]
    [InlineData("AFI Movie of the Year", false)]
    [InlineData(null, false)]
    public void Reconoce_las_listas(string? categoria, bool esperado)
    {
        Assert.Equal(esperado, ServicioPremios.EsLista(categoria));
    }

    [Fact]
    public void Indexa_las_personas_por_obra_y_categoria()
    {
        var personas = PremiosPersonas.Interpretar("""
            {"Personas":{
              "b278d24b015eab8209609933e2f652ff":[{"Nombre":"Óscar","Edicion":"1993","Categoria":"Mejor actor principal",
                "Obra":"Sin perdón","ObraId":"0f11f0cfc6b5ccb01f2031d46df2eec3","Carpeta":"Óscar/Óscar 1993/Mejor actor principal"}],
              "11111111111111111111111111111111":[{"Nombre":"Óscar","Edicion":"1993","Categoria":"Mejor actor principal",
                "Obra":"Otra","Carpeta":"Óscar/Óscar 1993/Mejor actor principal"}]
            }}
            """);

        Dictionary<string, List<System.Guid>> indice = PremiosPersonas.IndexarPorObra(personas);

        Assert.Single(indice);
        Assert.Contains(System.Guid.Parse("b278d24b015eab8209609933e2f652ff"),
            indice["0f11f0cfc6b5ccb01f2031d46df2eec3\u0000Óscar/Óscar 1993/Mejor actor principal"]);
    }
}
