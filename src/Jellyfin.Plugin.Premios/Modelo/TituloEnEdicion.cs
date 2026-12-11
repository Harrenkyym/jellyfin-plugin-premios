using System;
using System.Collections.Generic;

namespace Jellyfin.Plugin.Premios.Modelo;

/// <summary>Un título de la videoteca y sus candidaturas en una edición de un premio.</summary>
/// <param name="ItemId">Película o serie.</param>
/// <param name="Premios">Sus candidaturas en esa edición, en el orden del .nfo.</param>
/// <param name="Item">El elemento de Jellyfin (para comprobar qué ve cada usuario sin volver a buscarlo).</param>
public sealed record TituloEnEdicion(Guid ItemId, IReadOnlyList<Premio> Premios, MediaBrowser.Controller.Entities.BaseItem Item);

/// <summary>Índice de premios en un momento dado.</summary>
/// <param name="Fecha">Cuándo se construyó (UTC).</param>
/// <param name="PorPremio">Premio → edición → títulos.</param>
public sealed record Indice(DateTime Fecha, IReadOnlyDictionary<string, Dictionary<string, List<TituloEnEdicion>>> PorPremio);
