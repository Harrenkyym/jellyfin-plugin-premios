using Jellyfin.Plugin.Premios.Modelo;
using Jellyfin.Plugin.Premios.Servicios;
using Xunit;

namespace Jellyfin.Plugin.Premios.Tests;

public class InyeccionWebTests
{
    [Fact]
    public void Usa_la_clave_comun_index_html()
    {
        // File Transformation busca primero la clave exacta: con otra clave (p. ej. una regex)
        // nuestra transformación se ignora en cuanto otro plugin registra «index.html».
        Assert.Equal("index.html", InyeccionWeb.PatronIndex);
    }

    [Fact]
    public void No_toca_los_chunks_que_tambien_casan_con_la_clave()
    {
        // Como regex, «index.html» casa también con «session-login-index-html.<hash>.chunk.js».
        Assert.Matches(InyeccionWeb.PatronIndex, "session-login-index-html.748f2ea433c30fd200a8.chunk.js");
        const string chunk = "\"use strict\";(self.webpackChunk=self.webpackChunk||[]).push([[7],{1:e=>{e.exports=\"<div></div>\"}}]);";

        Assert.Equal(chunk, InyeccionWeb.TransformarIndex(new PayloadParche { Contents = chunk }));
    }

    [Fact]
    public void Convive_con_otros_plugins_en_la_misma_cadena()
    {
        const string html = "<html><body><div id=\"reactRoot\"></div><script plugin=\"PluginPages\" src=\"/PluginPages/inject.js\" defer></script></body></html>";

        string r = InyeccionWeb.TransformarIndex(new PayloadParche { Contents = html });

        Assert.Contains("plugin=\"PluginPages\"", r, System.StringComparison.Ordinal);
        Assert.Contains("plugin=\"Premios\"", r, System.StringComparison.Ordinal);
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
