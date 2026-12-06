using System.Text.RegularExpressions;
using Jellyfin.Plugin.Premios.Modelo;
using Jellyfin.Plugin.Premios.Servicios;
using Xunit;

namespace Jellyfin.Plugin.Premios.Tests;

public class InyeccionWebTests
{
    [Theory]
    [InlineData("index.html", true)]
    [InlineData("/web/index.html", true)]
    [InlineData("session-login-index-html.748f2ea433c30fd200a8.chunk.js", false)]
    [InlineData("itemDetails-index-html.fc20dbd21fff214b6611.chunk.js", false)]
    [InlineData("index.html.js", false)]
    public void El_patron_solo_casa_con_index_html(string fichero, bool casa)
    {
        Assert.Equal(casa, Regex.IsMatch(fichero, InyeccionWeb.PatronIndex));
    }

    [Fact]
    public void Inserta_estilos_y_script_antes_de_body()
    {
        string html = "<html><head></head><body><div></div></body></html>";

        string r = InyeccionWeb.TransformarIndex(new PayloadParche { Contents = html });

        Assert.Contains("../Premios/premios.css?v=", r, System.StringComparison.Ordinal);
        Assert.Matches("<script plugin=\"Premios\" src=\"\\.\\./Premios/premios\\.js\\?v=[^\"]+\" defer></script></body>", r);
    }

    [Fact]
    public void Es_idempotente()
    {
        string una = InyeccionWeb.TransformarIndex(new PayloadParche { Contents = "<body></body>" });

        Assert.Equal(una, InyeccionWeb.TransformarIndex(new PayloadParche { Contents = una }));
    }

    [Fact]
    public void No_toca_lo_que_no_es_html()
    {
        const string js = "(self.webpackChunk=self.webpackChunk||[]).push([[1],{}]);";

        Assert.Equal(js, InyeccionWeb.TransformarIndex(new PayloadParche { Contents = js }));
    }
}
