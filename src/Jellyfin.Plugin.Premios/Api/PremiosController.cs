using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Mime;
using System.Reflection;
using System.Security.Claims;
using Jellyfin.Plugin.Premios.Modelo;
using Jellyfin.Plugin.Premios.Servicios;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.Premios.Api;

/// <summary>
/// API del plugin. La usan Jellyfin web (script inyectado) y el fork de Wholphin.
/// Todas las rutas de datos exigen el token de Jellyfin del usuario y respetan lo que ese usuario puede ver.
/// </summary>
[ApiController]
[Route("Premios")]
[Produces(MediaTypeNames.Application.Json)]
public class PremiosController : ControllerBase
{
    private const string ClaimUsuario = "Jellyfin-UserId";

    private const string ClaimClaveApi = "Jellyfin-IsApiKey";

    private readonly ILibraryManager _biblioteca;
    private readonly IUserManager _usuarios;
    private readonly ServicioPremios _premios;
    private readonly PremiosPersonas _personas;
    private readonly IndicePremios _indice;
    private readonly InfoPremios _info;

    /// <summary>
    /// Initializes a new instance of the <see cref="PremiosController"/> class.
    /// </summary>
    /// <param name="biblioteca">Biblioteca.</param>
    /// <param name="usuarios">Usuarios.</param>
    /// <param name="premios">Servicio de premios.</param>
    /// <param name="personas">Premios de las personas.</param>
    /// <param name="indice">Índice de premios de la videoteca.</param>
    /// <param name="info">Qué es cada premio.</param>
    public PremiosController(ILibraryManager biblioteca, IUserManager usuarios, ServicioPremios premios, PremiosPersonas personas, IndicePremios indice, InfoPremios info)
    {
        _indice = indice;
        _info = info;
        _personas = personas;
        _biblioteca = biblioteca;
        _usuarios = usuarios;
        _premios = premios;
    }

    /// <summary>
    /// Premios de un elemento. Si el elemento es una colección de categoría de la biblioteca Premios,
    /// devuelve además sus ganadoras.
    /// </summary>
    /// <param name="itemId">Id del elemento.</param>
    /// <returns>Premios y, en su caso, ganadoras.</returns>
    /// <response code="200">Datos del elemento (listas vacías si no tiene premios).</response>
    /// <response code="404">No existe o el usuario no puede verlo.</response>
    [HttpGet("Items/{itemId}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<RespuestaItem> GetItem([FromRoute] Guid itemId)
    {
        Func<BaseItem, bool>? visible = Visibilidad();
        if (visible is null)
        {
            return Unauthorized();
        }

        BaseItem? item = _biblioteca.GetItemById(itemId);
        if (item is null || !visible(item))
        {
            return NotFound();
        }

        List<PremioDto> premios = _premios.PremiosDe(item).Select(p => ADto(p, visible, item.Id)).ToList();
        string? carpeta = _premios.CarpetaRelativa(item);
        bool esEdicion = item is BoxSet && ServicioPremios.EsEdicion(carpeta);
        bool esCategoria = item is BoxSet && carpeta is not null && !esEdicion;
        IReadOnlyList<Guid> ganadoras = esCategoria || esEdicion
            ? _premios.Ganadoras((BoxSet)item, visible).Select(i => i.Id).ToList()
            : Array.Empty<Guid>();

        return new RespuestaItem(item.Id, premios, esCategoria, carpeta, ganadoras, esEdicion, item is Person);
    }

    /// <summary>Ganadoras de una colección de categoría de la biblioteca Premios.</summary>
    /// <param name="coleccionId">Id de la colección.</param>
    /// <returns>Ids de las ganadoras.</returns>
    /// <response code="200">Ganadoras (lista vacía si no es una categoría de Premios).</response>
    /// <response code="404">No existe, no es una colección o el usuario no puede verla.</response>
    [HttpGet("Colecciones/{coleccionId}/Ganadoras")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<RespuestaGanadoras> GetGanadoras([FromRoute] Guid coleccionId)
    {
        Func<BaseItem, bool>? visible = Visibilidad();
        if (visible is null)
        {
            return Unauthorized();
        }

        if (_biblioteca.GetItemById(coleccionId) is not BoxSet coleccion || !visible(coleccion))
        {
            return NotFound();
        }

        return new RespuestaGanadoras(
            coleccion.Id,
            _premios.CarpetaRelativa(coleccion),
            _premios.Ganadoras(coleccion, visible).Select(i => i.Id).ToList());
    }

    /// <summary>
    /// Candidaturas de la colección de una edición («Óscar 2025»): qué categorías ganó cada elemento y a cuáles
    /// estuvo nominado, y las categorías de la edición en el orden de la gala (para la barra de filtro).
    /// </summary>
    /// <param name="coleccionId">Id de la colección de la edición.</param>
    /// <returns>Categorías y elementos.</returns>
    /// <response code="200">Candidaturas (listas vacías si la colección no es una edición de Premios).</response>
    /// <response code="404">No existe, no es una colección o el usuario no puede verla.</response>
    [HttpGet("Colecciones/{coleccionId}/Candidaturas")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<RespuestaCandidaturas> GetCandidaturas([FromRoute] Guid coleccionId)
    {
        Func<BaseItem, bool>? visible = Visibilidad();
        if (visible is null)
        {
            return Unauthorized();
        }

        if (_biblioteca.GetItemById(coleccionId) is not BoxSet coleccion || !visible(coleccion))
        {
            return NotFound();
        }

        IReadOnlyList<CandidaturasDe> datos = _premios.Candidaturas(coleccion, visible);
        IReadOnlyList<string> categorias = OrdenCategorias.Ordenar(
            datos.SelectMany(d => d.Premios).Select(p => p.Categoria).Distinct(StringComparer.Ordinal));
        var posicion = categorias.Select((c, i) => (c, i)).ToDictionary(x => x.c, x => x.i, StringComparer.Ordinal);

        List<ElementoEdicion> elementos = datos
            .Where(d => d.Premios.Count > 0)
            .Select((d, orden) =>
            {
                var cands = d.Premios
                    .GroupBy(p => p.Categoria, StringComparer.Ordinal)
                    .Select(g =>
                    {
                        bool lista = ServicioPremios.EsLista(g.Key);
                        return new CandidaturaDto(
                            g.Key,
                            !lista && g.Any(p => p.Ganadora),
                            lista,
                            Interpretes(d.Item.Id, g.Key, g.First().Carpeta));
                    })
                    .OrderByDescending(c => c.Ganadora)
                    .ThenBy(c => posicion[c.Categoria])
                    .ToList();
                return (orden, e: new ElementoEdicion(d.Item.Id, cands.Count(c => c.Ganadora), cands));
            })
            .OrderByDescending(x => x.e.Ganadas)
            .ThenByDescending(x => x.e.Categorias.Count)
            .ThenBy(x => x.orden)
            .Select(x => x.e)
            .ToList();

        return new RespuestaCandidaturas(coleccion.Id, _premios.CarpetaRelativa(coleccion), categorias, elementos);
    }

    /// <summary>Premios y nominaciones de una persona (dirección, interpretación, guion, música…).</summary>
    /// <param name="personaId">Id de la persona.</param>
    /// <returns>Sus premios, con los enlaces a la obra y a la biblioteca Premios ya resueltos.</returns>
    /// <response code="200">Premios (lista vacía si no tiene).</response>
    /// <response code="404">No existe, no es una persona o el usuario no puede verla.</response>
    [HttpGet("Personas/{personaId}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<RespuestaPersona> GetPersona([FromRoute] Guid personaId)
    {
        Func<BaseItem, bool>? visible = Visibilidad();
        if (visible is null)
        {
            return Unauthorized();
        }

        if (_biblioteca.GetItemById(personaId) is not Person persona || !visible(persona))
        {
            return NotFound();
        }

        var resueltos = new Dictionary<string, BaseItem?>(StringComparer.Ordinal);
        BaseItem? Resolver(string? carpeta)
        {
            if (carpeta is null)
            {
                return null;
            }

            if (!resueltos.TryGetValue(carpeta, out BaseItem? i))
            {
                i = _premios.Resolver(carpeta);
                resueltos[carpeta] = i;
            }

            return i is not null && visible(i) ? i : null;
        }

        List<PremioPersonaDto> premios = _personas.De(persona.Id).Select(p =>
        {
            string? carpeta = NfoPremios.NormalizarCarpeta(p.Carpeta);
            string[] partes = carpeta?.Split('/') ?? Array.Empty<string>();
            BaseItem? edicion = partes.Length >= 2 ? Resolver(partes[0] + "/" + partes[1]) : null;
            Guid? obra = null;
            if (Guid.TryParse(p.ObraId, out Guid oid) && _biblioteca.GetItemById(oid) is BaseItem o && visible(o))
            {
                obra = o.Id;
            }

            return new PremioPersonaDto(
                p.Nombre,
                p.Edicion,
                p.Categoria,
                p.Ganadora,
                p.Obra,
                obra,
                carpeta,
                Resolver(carpeta)?.Id,
                edicion?.Id,
                partes.Length >= 1 ? Resolver(partes[0])?.Id : null,
                edicion is BoxSet);
        }).ToList();

        return new RespuestaPersona(persona.Id, premios);
    }

    /// <summary>
    /// Vista de premios sin colecciones: lista de premios, ediciones de un premio, títulos de una edición o
    /// títulos de una categoría en todos los años. Sustituye a las colecciones de la biblioteca Premios.
    /// </summary>
    /// <param name="premio">Premio («Óscar»). Sin él, la lista de premios.</param>
    /// <param name="edicion">Edición («2024»). Con premio y sin edición ni categoría, la lista de ediciones.</param>
    /// <param name="categoria">Categoría exacta. Con edición, filtra; sin edición, la categoría en todos los años.</param>
    /// <param name="resultado">ganadora (ganaron algo), nominada (no ganaron nada) o todas.</param>
    /// <returns>Premios, ediciones o títulos.</returns>
    /// <response code="200">Vista (listas vacías si no hay nada).</response>
    [HttpGet("Vista")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult<RespuestaVista> GetVista(
        [FromQuery] string? premio,
        [FromQuery] string? edicion,
        [FromQuery] string? categoria,
        [FromQuery] string? resultado)
    {
        Func<BaseItem, bool>? visible = Visibilidad();
        if (visible is null)
        {
            return Unauthorized();
        }

        string modo = resultado?.ToLowerInvariant() switch
        {
            "ganadora" or "ganadoras" => "ganadora",
            "nominada" or "nominadas" => "nominada",
            _ => "todas",
        };
        Indice? indice = _indice.Actual();
        if (indice is null)
        {
            // Aún se está preparando (unos segundos tras arrancar Jellyfin): la web vuelve a preguntar.
            return new RespuestaVista(premio, edicion, categoria, modo, null, null, null, null, null, null, true);
        }

        // Qué ve este usuario, con los elementos que ya guarda el índice (sin volver a buscarlos).
        var vistos = new Dictionary<Guid, bool>();
        bool VeT(TituloEnEdicion t)
        {
            if (!vistos.TryGetValue(t.ItemId, out bool v))
            {
                v = visible(t.Item);
                vistos[t.ItemId] = v;
            }

            return v;
        }

        static bool Gana(Premio p) => p.Ganadora && !ServicioPremios.EsLista(p.Categoria);

        if (string.IsNullOrWhiteSpace(premio))
        {
            List<ResumenPremio> premios = indice.PorPremio
                .Select(kv => new
                {
                    Nombre = kv.Key,
                    Ediciones = kv.Value.Count(e => e.Value.Any(t => VeT(t))),
                    Titulos = kv.Value.SelectMany(e => e.Value).Where(VeT).Select(t => t.ItemId).Distinct().Count(),
                })
                .Where(x => x.Titulos > 0)
                .OrderBy(x => OrdenPremios.Rango(x.Nombre))
                .ThenBy(x => x.Nombre, StringComparer.CurrentCulture)
                .Select(x => new ResumenPremio(x.Nombre, _info.De(x.Nombre).Tipo, x.Ediciones, x.Titulos))
                .ToList();
            return new RespuestaVista(null, null, null, modo, null, null, premios, null, null, null);
        }

        (string? tipo, string? descripcion) = _info.De(premio);
        if (!indice.PorPremio.TryGetValue(premio, out Dictionary<string, List<TituloEnEdicion>>? ediciones))
        {
            return new RespuestaVista(premio, edicion, categoria, modo, tipo, descripcion, null, Array.Empty<ResumenEdicion>(), Array.Empty<string>(), Array.Empty<ElementoVista>());
        }

        if (string.IsNullOrWhiteSpace(edicion) && string.IsNullOrWhiteSpace(categoria))
        {
            List<ResumenEdicion> lista = ediciones
                .Select(e => new ResumenEdicion(
                    e.Key,
                    e.Value.Count(t => VeT(t)),
                    e.Value.Count(t => VeT(t) && t.Premios.Any(Gana))))
                .Where(e => e.Titulos > 0)
                .OrderByDescending(e => e.Edicion, StringComparer.Ordinal)
                .ToList();
            return new RespuestaVista(premio, null, null, modo, tipo, descripcion, null, lista, null, null);
        }

        // Títulos de una edición, o de una categoría en todos los años.
        IEnumerable<(string Edicion, TituloEnEdicion Titulo)> fuente = string.IsNullOrWhiteSpace(edicion)
            ? ediciones.SelectMany(e => e.Value.Select(t => (e.Key, t)))
            : (ediciones.TryGetValue(edicion, out List<TituloEnEdicion>? t1) ? t1 : new List<TituloEnEdicion>()).Select(t => (edicion, t));
        var titulos = fuente
            .Where(x => VeT(x.Titulo))
            .Select(x => (x.Edicion, x.Titulo.ItemId, Premios: (IReadOnlyList<Premio>)x.Titulo.Premios
                .Where(p => string.IsNullOrWhiteSpace(edicion) ? string.Equals(p.Categoria, categoria, StringComparison.Ordinal) : true)
                .ToList()))
            .Where(x => x.Premios.Count > 0)
            .ToList();

        IReadOnlyList<string> categorias = OrdenCategorias.Ordenar(
            titulos.SelectMany(x => x.Premios).Select(p => p.Categoria).Distinct(StringComparer.Ordinal));
        var posicion = categorias.Select((c, i) => (c, i)).ToDictionary(x => x.c, x => x.i, StringComparer.Ordinal);

        List<ElementoVista> elementos = titulos
            .Select((x, orden) =>
            {
                var cands = x.Premios
                    .GroupBy(p => p.Categoria, StringComparer.Ordinal)
                    .Select(g =>
                    {
                        bool lista = ServicioPremios.EsLista(g.Key);
                        return new CandidaturaDto(g.Key, !lista && g.Any(p => p.Ganadora), lista, Interpretes(x.ItemId, g.Key, g.First().Carpeta));
                    })
                    .OrderByDescending(c => c.Ganadora)
                    .ThenBy(c => posicion[c.Categoria])
                    .ToList();
                return (orden, e: new ElementoVista(x.ItemId, string.IsNullOrWhiteSpace(edicion) ? x.Edicion : null, cands.Count(c => c.Ganadora), cands));
            })
            .Where(x => !string.IsNullOrWhiteSpace(edicion) && !string.IsNullOrWhiteSpace(categoria)
                ? x.e.Categorias.Any(c => string.Equals(c.Categoria, categoria, StringComparison.Ordinal))
                : true)
            .Where(x => modo switch
            {
                "ganadora" => !string.IsNullOrWhiteSpace(edicion) && !string.IsNullOrWhiteSpace(categoria)
                    ? x.e.Categorias.Any(c => c.Ganadora && string.Equals(c.Categoria, categoria, StringComparison.Ordinal))
                    : x.e.Ganadas > 0,
                "nominada" => x.e.Ganadas == 0,
                _ => true,
            })
            .OrderByDescending(x => string.IsNullOrWhiteSpace(edicion) ? x.e.Edicion : null, StringComparer.Ordinal)
            .ThenByDescending(x => x.e.Ganadas)
            .ThenByDescending(x => x.e.Categorias.Count)
            .ThenBy(x => x.orden)
            .Select(x => x.e)
            .ToList();

        return new RespuestaVista(premio, edicion, categoria, modo, tipo, descripcion, null, null, categorias, elementos);
    }

    /// <summary>Opciones de presentación (para los clientes).</summary>
    /// <returns>Configuración visible.</returns>
    [HttpGet("Config")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<RespuestaConfig> GetConfig()
    {
        Configuration.PluginConfiguration c = Plugin.Instance?.Configuration ?? new Configuration.PluginConfiguration();
        return new RespuestaConfig(
            c.MostrarBloqueFicha,
            c.TituloBloque,
            c.MostrarBanda,
            c.TextoBanda,
            Plugin.Instance?.Version.ToString() ?? "0",
            BibliotecaPremiosId(c.BibliotecaPremios));
    }

    private Guid? BibliotecaPremiosId(string? nombre)
    {
        string? id = _biblioteca.GetVirtualFolders()
            .FirstOrDefault(v => string.Equals(v.Name, nombre ?? "Premios", StringComparison.OrdinalIgnoreCase))?.ItemId;
        return Guid.TryParse(id, out Guid g) ? g : null;
    }

    /// <summary>Script de Jellyfin web (lo inyecta File Transformation en index.html).</summary>
    /// <returns>JavaScript.</returns>
    [HttpGet("premios.js")]
    [AllowAnonymous]
    [Produces("application/javascript")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult GetScript() => Recurso("premios.js", "application/javascript; charset=utf-8");

    /// <summary>Estilos de Jellyfin web.</summary>
    /// <returns>CSS.</returns>
    [HttpGet("premios.css")]
    [AllowAnonymous]
    [Produces("text/css")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult GetEstilos() => Recurso("premios.css", "text/css; charset=utf-8");

    private ActionResult Recurso(string nombre, string tipo)
    {
        Stream? s = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream(typeof(Plugin).Namespace + ".Web." + nombre);
        if (s is null)
        {
            return NotFound();
        }

        // Las URL llevan ?v=<versión>: se puede cachear sin miedo.
        Response.Headers.CacheControl = "public, max-age=86400";
        return File(s, tipo);
    }

    private Func<BaseItem, bool>? Visibilidad()
    {
        // Clave de API del servidor (Panel → Claves de API): acceso de administrador, sin usuario.
        if (string.Equals(User.FindFirstValue(ClaimClaveApi), "true", StringComparison.OrdinalIgnoreCase))
        {
            return _ => true;
        }

        string? id = User.FindFirstValue(ClaimUsuario);
        if (!Guid.TryParse(id, out Guid uid) || uid == Guid.Empty)
        {
            return null;
        }

        var usuario = _usuarios.GetUserById(uid);
        if (usuario is null)
        {
            return null;
        }

        return i => i.IsVisible(usuario);
    }

    // Nombres de quien recibió (o estuvo nominado por) una categoría de interpretación con esa obra.
    private List<string>? Interpretes(Guid obra, string categoria, string? carpeta)
    {
        int peso = OrdenCategorias.Peso(categoria);
        if (peso < 3 || peso > 6 || carpeta is null)
        {
            return null;
        }

        List<string> nombres = _personas.PersonasDe(obra, carpeta)
            .Select(id => _biblioteca.GetItemById(id)?.Name)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => n!)
            .ToList();
        return nombres.Count > 0 ? nombres : null;
    }

    private PremioDto ADto(Premio p, Func<BaseItem, bool> visible, Guid obra)
    {
        Guid? Id(string? carpeta)
        {
            BaseItem? i = _premios.Resolver(carpeta);
            return i is not null && visible(i) ? i.Id : null;
        }

        string? edicion = null, premio = null;
        BaseItem? itemEdicion = null;
        if (p.Carpeta is not null)
        {
            string[] partes = p.Carpeta.Split('/');
            premio = partes[0];
            edicion = partes.Length >= 2 ? partes[0] + "/" + partes[1] : null;
            itemEdicion = _premios.Resolver(edicion);
        }

        bool lista = ServicioPremios.EsLista(p.Categoria);
        return new PremioDto(
            p.Nombre,
            p.Edicion,
            p.Categoria,
            lista ? "lista" : p.Resultado,
            p.Ganadora && !lista,
            p.Carpeta,
            Id(p.Carpeta),
            itemEdicion is not null && visible(itemEdicion) ? itemEdicion.Id : null,
            Id(premio),
            itemEdicion is BoxSet,
            lista,
            Interpretes(obra, p.Categoria, p.Carpeta));
    }
}
