using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Jellyfin.Plugin.Premios.Servicios;

/// <summary>
/// Orden de las categorías dentro de una edición, como en una gala: el premio principal, dirección,
/// interpretación, guion, película internacional, animación y documental; después el resto, en el orden
/// en que aparecen en los datos.
/// </summary>
public static class OrdenCategorias
{
    private static readonly string[] PremiosPrincipales =
    {
        "palma de oro", "leon de oro", "oso de oro", "concha de oro",
    };

    private static readonly string[] NoEsLaPrincipal =
    {
        "internacional", "extranjera", "habla no inglesa", "lengua no inglesa", "animacion", "animada",
        "documental", "corto", "europea", "iberoamericana", "novel", "opera prima", "debut", "television",
    };

    /// <summary>Ordena categorías respetando, entre las de igual peso, el orden de entrada.</summary>
    /// <param name="categorias">Categorías sin repetir, en el orden en que aparecen.</param>
    /// <returns>Categorías ordenadas.</returns>
    public static IReadOnlyList<string> Ordenar(IEnumerable<string> categorias)
    {
        ArgumentNullException.ThrowIfNull(categorias);
        return categorias
            .Select((c, i) => (c, i, peso: Peso(c)))
            .OrderBy(x => x.peso)
            .ThenBy(x => x.i)
            .Select(x => x.c)
            .ToList();
    }

    /// <summary>Peso de una categoría (menor = antes).</summary>
    /// <param name="categoria">Nombre de la categoría.</param>
    /// <returns>Peso.</returns>
    public static int Peso(string categoria)
    {
        string c = Simplificar(categoria);
        bool tiene(string s) => c.Contains(s, StringComparison.Ordinal);

        if (PremiosPrincipales.Any(tiene))
        {
            return 0;
        }

        if (tiene("pelicula") && !NoEsLaPrincipal.Any(tiene))
        {
            return 1;
        }

        if (tiene("direccion") || tiene("director"))
        {
            return NoEsLaPrincipal.Any(tiene) ? 20 : 2;
        }

        bool reparto = tiene("reparto") || tiene("secundari");
        if (tiene("actor") || tiene("interpretacion masculina"))
        {
            return reparto ? 5 : 3;
        }

        if (tiene("actriz") || tiene("interpretacion femenina"))
        {
            return reparto ? 6 : 4;
        }

        if (tiene("guion"))
        {
            return 7;
        }

        if (tiene("internacional") || tiene("extranjera") || tiene("habla no inglesa") || tiene("lengua no inglesa"))
        {
            return 8;
        }

        if (tiene("animacion") || tiene("animada"))
        {
            return 9;
        }

        if (tiene("documental"))
        {
            return 10;
        }

        return 20;
    }

    private static string Simplificar(string s)
    {
        string d = (s ?? string.Empty).ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);
        foreach (char ch in d)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(ch);
            }
        }

        return sb.ToString();
    }
}
