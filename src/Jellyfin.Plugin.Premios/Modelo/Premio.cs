using System;

namespace Jellyfin.Plugin.Premios.Modelo;

/// <summary>
/// Un premio o nominación tal como viene en el .nfo:
/// <c>&lt;premio nombre="Óscar" edicion="2024" categoria="Mejor película" resultado="ganadora" carpeta="Óscar/Óscar 2024/Mejor película"/&gt;</c>.
/// </summary>
/// <param name="Nombre">Nombre del premio (p. ej. «Óscar»).</param>
/// <param name="Edicion">Edición (normalmente el año).</param>
/// <param name="Categoria">Categoría.</param>
/// <param name="Resultado">«ganadora» o «nominada».</param>
/// <param name="Carpeta">Ruta relativa de la colección en la biblioteca Premios (con «/»).</param>
public sealed record Premio(string Nombre, string Edicion, string Categoria, string Resultado, string? Carpeta)
{
    /// <summary>Gets a value indicating whether es un premio ganado (no solo nominación).</summary>
    public bool Ganadora => string.Equals(Resultado, "ganadora", StringComparison.OrdinalIgnoreCase)
        || string.Equals(Resultado, "ganador", StringComparison.OrdinalIgnoreCase);
}
