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
public sealed record PremioDto(
    string Nombre,
    string Edicion,
    string Categoria,
    string Resultado,
    bool Ganadora,
    string? Carpeta,
    Guid? ColeccionId,
    Guid? EdicionId,
    Guid? PremioId);

/// <summary>Respuesta de <c>GET /Premios/Items/{itemId}</c>.</summary>
/// <param name="ItemId">Elemento consultado.</param>
/// <param name="Premios">Premios y nominaciones (películas y series).</param>
/// <param name="EsCategoria">Si el elemento es una colección de categoría de la biblioteca Premios.</param>
/// <param name="Carpeta">Ruta relativa del elemento en la biblioteca Premios (si está en ella).</param>
/// <param name="Ganadoras">Ids de las ganadoras de esa categoría (solo si es una categoría).</param>
public sealed record RespuestaItem(
    Guid ItemId,
    IReadOnlyList<PremioDto> Premios,
    bool EsCategoria,
    string? Carpeta,
    IReadOnlyList<Guid> Ganadoras);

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
public sealed record RespuestaConfig(bool MostrarBloqueFicha, string TituloBloque, bool MostrarBanda, string TextoBanda, string Version);

/// <summary>Carga que File Transformation pasa a la función de transformación.</summary>
public sealed class PayloadParche
{
    /// <summary>Gets or sets el contenido actual del fichero servido.</summary>
    [System.Text.Json.Serialization.JsonPropertyName("contents")]
    public string? Contents { get; set; }
}
