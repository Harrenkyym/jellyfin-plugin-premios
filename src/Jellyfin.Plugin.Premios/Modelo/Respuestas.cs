using System;
using System.Collections.Generic;

namespace Jellyfin.Plugin.Premios.Modelo;

/// <summary>Premio listo para pintar, con los enlaces ya resueltos.</summary>
/// <param name="Nombre">Premio («Óscar»).</param>
/// <param name="Edicion">Edición («2024»).</param>
/// <param name="Categoria">Categoría («Mejor película»).</param>
/// <param name="Resultado">«ganadora» o «nominada».</param>
/// <param name="Ganadora">Si lo ganó.</param>
/// <param name="Carpeta">Ruta relativa en la biblioteca Premios.</param>
/// <param name="ColeccionId">Colección de la categoría (null si no existe o no es visible).</param>
/// <param name="EdicionId">Carpeta de la edición.</param>
/// <param name="PremioId">Carpeta del premio.</param>
/// <param name="EdicionEsColeccion">Si la edición es una colección (se abre su ficha; si no, su listado de carpeta).</param>
/// <param name="EsLista">Si no es un premio sino la presencia en una lista (p. ej. las 10 películas del año del AFI).</param>
/// <param name="Interpretes">En las categorías de interpretación, quién la recibió o estuvo nominado (si se sabe).</param>
public sealed record PremioDto(
    string Nombre,
    string Edicion,
    string Categoria,
    string Resultado,
    bool Ganadora,
    string? Carpeta,
    Guid? ColeccionId,
    Guid? EdicionId,
    Guid? PremioId,
    bool EdicionEsColeccion,
    bool EsLista,
    IReadOnlyList<string>? Interpretes);

/// <summary>Respuesta de <c>GET /Premios/Items/{itemId}</c>.</summary>
/// <param name="ItemId">Elemento consultado.</param>
/// <param name="Premios">Premios y nominaciones (películas y series).</param>
/// <param name="EsCategoria">Si el elemento es una colección de categoría de la biblioteca Premios.</param>
/// <param name="Carpeta">Ruta relativa del elemento en la biblioteca Premios (si está en ella).</param>
/// <param name="Ganadoras">Ids de las ganadoras: de esa categoría, o de alguna categoría si es una edición.</param>
/// <param name="EsEdicion">Si el elemento es la colección de una edición de la biblioteca Premios.</param>
/// <param name="EsPersona">Si el elemento es una persona (sus premios, en <c>GET /Premios/Personas/{id}</c>).</param>
public sealed record RespuestaItem(
    Guid ItemId,
    IReadOnlyList<PremioDto> Premios,
    bool EsCategoria,
    string? Carpeta,
    IReadOnlyList<Guid> Ganadoras,
    bool EsEdicion,
    bool EsPersona);

/// <summary>Premio o nominación de una persona, listo para pintar.</summary>
/// <param name="Nombre">Premio («Óscar»).</param>
/// <param name="Edicion">Edición («1993»).</param>
/// <param name="Categoria">Categoría.</param>
/// <param name="Ganadora">Si lo ganó.</param>
/// <param name="Obra">Título de la obra por la que se le premió o nominó.</param>
/// <param name="ObraId">La obra en la videoteca (null si no está o no es visible).</param>
/// <param name="Carpeta">Ruta relativa de la categoría en la biblioteca Premios.</param>
/// <param name="ColeccionId">Colección de la categoría (null si no existe o no es visible).</param>
/// <param name="EdicionId">Edición (colección o carpeta).</param>
/// <param name="PremioId">Carpeta del premio.</param>
/// <param name="EdicionEsColeccion">Si la edición es una colección.</param>
public sealed record PremioPersonaDto(
    string Nombre,
    string Edicion,
    string Categoria,
    bool Ganadora,
    string? Obra,
    Guid? ObraId,
    string? Carpeta,
    Guid? ColeccionId,
    Guid? EdicionId,
    Guid? PremioId,
    bool EdicionEsColeccion);

/// <summary>Respuesta de <c>GET /Premios/Personas/{personaId}</c>.</summary>
/// <param name="PersonaId">Persona.</param>
/// <param name="Premios">Sus premios y nominaciones.</param>
public sealed record RespuestaPersona(Guid PersonaId, IReadOnlyList<PremioPersonaDto> Premios);

/// <summary>Una candidatura de un elemento en una edición.</summary>
/// <param name="Categoria">Categoría.</param>
/// <param name="Ganadora">Si la ganó (nunca en una lista).</param>
/// <param name="EsLista">Si es la presencia en una lista, no un premio.</param>
/// <param name="Interpretes">En las categorías de interpretación, quién (si se sabe).</param>
public sealed record CandidaturaDto(string Categoria, bool Ganadora, bool EsLista, IReadOnlyList<string>? Interpretes);

/// <summary>Un elemento de la colección de una edición y sus candidaturas.</summary>
/// <param name="ItemId">Elemento.</param>
/// <param name="Ganadas">Número de categorías ganadas.</param>
/// <param name="Categorias">Candidaturas: primero las ganadas; cada grupo, en el orden de la edición.</param>
public sealed record ElementoEdicion(Guid ItemId, int Ganadas, IReadOnlyList<CandidaturaDto> Categorias);

/// <summary>Respuesta de <c>GET /Premios/Colecciones/{id}/Candidaturas</c>.</summary>
/// <param name="ColeccionId">Colección de la edición.</param>
/// <param name="Carpeta">Ruta relativa («Óscar/Óscar 2025»).</param>
/// <param name="Categorias">Categorías con alguna candidata visible, en el orden de la gala.</param>
/// <param name="Elementos">Elementos: primero los que más ganaron, después los de más candidaturas.</param>
public sealed record RespuestaCandidaturas(
    Guid ColeccionId,
    string? Carpeta,
    IReadOnlyList<string> Categorias,
    IReadOnlyList<ElementoEdicion> Elementos);

/// <summary>Respuesta de <c>GET /Premios/Colecciones/{id}/Ganadoras</c>.</summary>
/// <param name="ColeccionId">Colección.</param>
/// <param name="Carpeta">Ruta relativa de la colección en la biblioteca Premios.</param>
/// <param name="Ganadoras">Ids de las ganadoras.</param>
public sealed record RespuestaGanadoras(Guid ColeccionId, string? Carpeta, IReadOnlyList<Guid> Ganadoras);

/// <summary>Opciones de presentación para los clientes.</summary>
/// <param name="MostrarBloqueFicha">Mostrar el bloque en la ficha.</param>
/// <param name="TituloBloque">Título del bloque.</param>
/// <param name="MostrarBanda">Mostrar la banda en la ganadora.</param>
/// <param name="TextoBanda">Texto de la banda.</param>
/// <param name="Version">Versión del plugin.</param>
/// <param name="BibliotecaId">Id de la biblioteca Premios (al abrirla, la web muestra la vista de premios).</param>
public sealed record RespuestaConfig(bool MostrarBloqueFicha, string TituloBloque, bool MostrarBanda, string TextoBanda, string Version, Guid? BibliotecaId);

/// <summary>Carga que File Transformation pasa a la función de transformación.</summary>
public sealed class PayloadParche
{
    /// <summary>Gets or sets el contenido actual del fichero servido.</summary>
    [System.Text.Json.Serialization.JsonPropertyName("contents")]
    public string? Contents { get; set; }
}

/// <summary>Un premio en la vista de premios.</summary>
/// <param name="Nombre">Premio («Óscar»).</param>
/// <param name="Tipo">premio | festival | critica | gremio | lista (si se sabe).</param>
/// <param name="Ediciones">Ediciones con algún título de la videoteca.</param>
/// <param name="Titulos">Títulos distintos de la videoteca con alguna candidatura.</param>
public sealed record ResumenPremio(string Nombre, string? Tipo, int Ediciones, int Titulos);

/// <summary>Una edición en la vista de un premio.</summary>
/// <param name="Edicion">Edición («2024»).</param>
/// <param name="Titulos">Títulos de la videoteca con alguna candidatura.</param>
/// <param name="Ganadoras">De ellos, los que ganaron algo.</param>
public sealed record ResumenEdicion(string Edicion, int Titulos, int Ganadoras);

/// <summary>Un título en la vista de una edición (o de una categoría de todos los años).</summary>
/// <param name="ItemId">Película o serie.</param>
/// <param name="Edicion">Edición (solo en la vista de una categoría de todos los años).</param>
/// <param name="Ganadas">Categorías ganadas.</param>
/// <param name="Categorias">Candidaturas: primero las ganadas; cada grupo, en el orden de la gala.</param>
public sealed record ElementoVista(Guid ItemId, string? Edicion, int Ganadas, IReadOnlyList<CandidaturaDto> Categorias);

/// <summary>Respuesta de <c>GET /Premios/Vista</c>. Según los parámetros, trae premios, ediciones o títulos.</summary>
/// <param name="Premio">Premio pedido.</param>
/// <param name="Edicion">Edición pedida.</param>
/// <param name="Categoria">Categoría pedida.</param>
/// <param name="Resultado">ganadora | nominada | todas.</param>
/// <param name="Tipo">Tipo del premio (premio, festival, critica, gremio, lista), si se sabe.</param>
/// <param name="Descripcion">Qué es el premio, desde cuándo, quién lo da y su objetivo, si se sabe.</param>
/// <param name="Premios">Sin premio: todos los premios con títulos en la videoteca.</param>
/// <param name="Ediciones">Con premio y sin edición ni categoría: sus ediciones, de la más reciente a la más antigua.</param>
/// <param name="Categorias">Con edición: sus categorías en el orden de la gala (para la barra de filtro).</param>
/// <param name="Elementos">Con edición o categoría: los títulos, primero los que más ganaron.</param>
/// <param name="Preparando">Si el índice aún se está preparando (vuelve a preguntar en unos segundos).</param>
public sealed record RespuestaVista(
    string? Premio,
    string? Edicion,
    string? Categoria,
    string Resultado,
    string? Tipo,
    string? Descripcion,
    IReadOnlyList<ResumenPremio>? Premios,
    IReadOnlyList<ResumenEdicion>? Ediciones,
    IReadOnlyList<string>? Categorias,
    IReadOnlyList<ElementoVista>? Elementos,
    bool Preparando = false);
