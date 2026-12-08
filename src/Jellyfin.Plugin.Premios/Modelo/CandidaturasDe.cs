using System.Collections.Generic;
using MediaBrowser.Controller.Entities;

namespace Jellyfin.Plugin.Premios.Modelo;

/// <summary>Un elemento de la colección de una edición y sus premios de esa edición.</summary>
/// <param name="Item">Película o serie.</param>
/// <param name="Premios">Sus premios de esa edición, en el orden del .nfo.</param>
public sealed record CandidaturasDe(BaseItem Item, IReadOnlyList<Premio> Premios);
