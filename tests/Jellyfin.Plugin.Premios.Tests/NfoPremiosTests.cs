using System.Linq;
using Jellyfin.Plugin.Premios.Modelo;
using Jellyfin.Plugin.Premios.Servicios;
using Xunit;

namespace Jellyfin.Plugin.Premios.Tests;

public class NfoPremiosTests
{
    private const string Nfo = """
        <?xml version="1.0" encoding="utf-8" standalone="yes"?>
        <movie>
          <title>Oppenheimer</title>
          <plot>Texto con &lt;premios&gt; que no es el bloque.</plot>
          <premios>
            <premio nombre="Óscar" edicion="2024" categoria="Mejor película" resultado="ganadora" carpeta="Óscar/Óscar 2024/Mejor película" />
            <premio nombre="Óscar" edicion="2024" categoria="Mejor actriz de reparto" resultado="nominada" carpeta="Óscar/Óscar 2024/Mejor actriz de reparto" />
            <premio nombre="Goya" edicion="2024" categoria="Mejor película europea" resultado="nominada" />
            <premio edicion="2024" categoria="Sin nombre" resultado="nominada" />
          </premios>
          <fileinfo><streamdetails /></fileinfo>
        </movie>
        """;

    [Fact]
    public void Lee_los_premios_en_orden()
    {
        var premios = NfoPremios.Leer(Nfo);

        Assert.Equal(3, premios.Count);
        Assert.Equal(new Premio("Óscar", "2024", "Mejor película", "ganadora", "Óscar/Óscar 2024/Mejor película"), premios[0]);
        Assert.True(premios[0].Ganadora);
        Assert.False(premios[1].Ganadora);
        Assert.Null(premios[2].Carpeta);
    }

    [Fact]
    public void Sin_bloque_devuelve_vacio()
    {
        Assert.Empty(NfoPremios.Leer("<movie><title>X</title></movie>"));
        Assert.Empty(NfoPremios.Leer("<movie><premios/></movie>"));
    }

    [Fact]
    public void Ignora_premios_que_no_cuelgan_de_la_raiz()
    {
        Assert.Empty(NfoPremios.Leer("<movie><otra><premios><premio nombre=\"A\" categoria=\"B\"/></premios></otra></movie>"));
    }

    [Fact]
    public void Nfo_mal_formado_lee_solo_el_bloque()
    {
        string roto = "<movie><title>A & B</title><premios><premio nombre=\"Óscar\" edicion=\"1998\" categoria=\"Mejor película\" resultado=\"ganadora\" carpeta=\"Óscar/Óscar 1998/Mejor película\"/></premios>";

        var premios = NfoPremios.Leer(roto);

        Assert.Single(premios);
        Assert.Equal("1998", premios[0].Edicion);
    }

    [Fact]
    public void Normaliza_unicode_a_NFC()
    {
        string nfd = "Óscar";
        var premios = NfoPremios.Leer($"<movie><premios><premio nombre=\"{nfd}\" categoria=\"C\" carpeta=\"{nfd}/{nfd} 2024/C\"/></premios></movie>");

        Assert.Equal("Óscar", premios[0].Nombre);
        Assert.Equal("Óscar/Óscar 2024/C", premios[0].Carpeta);
    }

    [Theory]
    [InlineData("Óscar/Óscar 2024/Mejor película", "Óscar/Óscar 2024/Mejor película")]
    [InlineData("/Óscar//Óscar 2024/ Mejor película /", "Óscar/Óscar 2024/Mejor película")]
    [InlineData("Óscar\\Óscar 2024\\Mejor película", "Óscar/Óscar 2024/Mejor película")]
    [InlineData("Óscar/../secreto", null)]
    [InlineData("  ", null)]
    [InlineData(null, null)]
    public void Normaliza_carpetas(string? entrada, string? esperado)
    {
        Assert.Equal(esperado, NfoPremios.NormalizarCarpeta(entrada));
    }

    [Fact]
    public void Candidatos_de_pelicula_y_serie()
    {
        var peli = NfoPremios.Candidatos("/data/Películas/Oppenheimer (2023)/Oppenheimer (2023).mkv", false)
            .Select(p => p.Replace('\\', '/')).ToList();
        Assert.Equal("/data/Películas/Oppenheimer (2023)/Oppenheimer (2023).nfo", peli[0]);
        Assert.Equal("/data/Películas/Oppenheimer (2023)/movie.nfo", peli[1]);

        var serie = NfoPremios.Candidatos("/data/Series/Fargo", true).Select(p => p.Replace('\\', '/')).ToList();
        Assert.Equal(new[] { "/data/Series/Fargo/tvshow.nfo" }, serie);
    }
}
