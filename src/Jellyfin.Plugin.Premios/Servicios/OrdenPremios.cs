using System;

namespace Jellyfin.Plugin.Premios.Servicios;

/// <summary>Orden de los premios (el mismo de la ficha): los grandes primero; el resto, por nombre.</summary>
public static class OrdenPremios
{
    private static readonly string[] Orden =
    {
        "Óscar", "Globos de Oro", "BAFTA", "César", "Goya", "Premios del Cine Europeo",
        "Festival de Cannes", "Festival de Venecia", "Berlinale", "Festival de San Sebastián",
    };

    /// <summary>Posición de un premio (los que no están en la lista, al final).</summary>
    /// <param name="premio">Nombre del premio.</param>
    /// <returns>Posición.</returns>
    public static int Rango(string premio)
    {
        int i = Array.IndexOf(Orden, premio);
        return i < 0 ? Orden.Length : i;
    }
}
