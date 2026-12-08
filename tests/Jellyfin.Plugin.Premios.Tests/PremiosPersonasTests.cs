using Jellyfin.Plugin.Premios.Servicios;
using Xunit;

namespace Jellyfin.Plugin.Premios.Tests;

public class PremiosPersonasTests
{
    private const string Json = """
        {"Version":1,"Generado":"2026-12-08T14:47:11+00:00","Personas":{
          "B278D24B-015E-AB82-0960-9933E2F652FF":[
            {"Nombre":"Óscar","Edicion":"1993","Categoria":"Mejor dirección","Ganadora":true,"Obra":"Sin perdón",
             "ObraId":"0123456789abcdef0123456789abcdef","Carpeta":"Óscar/Óscar 1993/Mejor dirección"},
            {"Nombre":"Óscar","Edicion":"1993","Categoria":"Mejor actor principal","Ganadora":false,"Obra":"Sin perdón"},
            {"Nombre":"","Edicion":"1993","Categoria":"Sin premio","Ganadora":false}
          ],
          "no-es-un-id":[{"Nombre":"Goya","Edicion":"2000","Categoria":"Mejor película","Ganadora":true}]
        }}
        """;

    [Fact]
    public void Lee_las_personas_por_id_en_formato_N()
    {
        var personas = PremiosPersonas.Interpretar(Json);

        Assert.Single(personas);
        var lista = personas["b278d24b015eab8209609933e2f652ff"];
        Assert.Equal(2, lista.Count);
        Assert.True(lista[0].Ganadora);
        Assert.Equal("Sin perdón", lista[0].Obra);
        Assert.Equal("Óscar/Óscar 1993/Mejor dirección", lista[0].Carpeta);
        Assert.Null(lista[1].ObraId);
    }

    [Fact]
    public void Sin_personas_devuelve_vacio()
    {
        Assert.Empty(PremiosPersonas.Interpretar("{\"Version\":1}"));
    }
}
