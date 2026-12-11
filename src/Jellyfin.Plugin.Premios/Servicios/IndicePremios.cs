using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.Premios.Modelo;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Premios.Servicios;

/// <summary>
/// Índice de todos los premios de la videoteca (premio → edición → títulos con sus candidaturas), sacado del
/// bloque &lt;premios&gt; de los .nfo. Sustituye a las colecciones de premios: la «vista» de un premio y año se
/// monta al momento desde aquí.
/// Se construye la primera vez que se pide y se rehace en segundo plano cada <see cref="Vida"/>; mientras
/// tanto se sigue sirviendo el anterior.
/// </summary>
public sealed class IndicePremios : IDisposable
{
    /// <summary>Cada cuánto se rehace.</summary>
    public static readonly TimeSpan Vida = TimeSpan.FromMinutes(10);

    private readonly ILibraryManager _biblioteca;
    private readonly ServicioPremios _premios;
    private readonly ILogger<IndicePremios> _log;
    private readonly SemaphoreSlim _construyendo = new(1, 1);
    private Indice? _indice;

    /// <summary>
    /// Initializes a new instance of the <see cref="IndicePremios"/> class.
    /// </summary>
    /// <param name="biblioteca">Biblioteca.</param>
    /// <param name="premios">Servicio de premios (lee los .nfo con caché).</param>
    /// <param name="log">Registro.</param>
    public IndicePremios(ILibraryManager biblioteca, ServicioPremios premios, ILogger<IndicePremios> log)
    {
        _biblioteca = biblioteca;
        _premios = premios;
        _log = log;
    }

    /// <summary>El índice actual (lo construye si aún no existe; si ha caducado, lo rehace en segundo plano).</summary>
    /// <param name="cancelar">Cancelación.</param>
    /// <returns>Índice.</returns>
    public async Task<Indice> ObtenerAsync(CancellationToken cancelar)
    {
        Indice? actual = _indice;
        if (actual is null)
        {
            await _construyendo.WaitAsync(cancelar).ConfigureAwait(false);
            try
            {
                actual = _indice ??= Construir();
            }
            finally
            {
                _construyendo.Release();
            }
        }
        else if (DateTime.UtcNow - actual.Fecha > Vida && _construyendo.Wait(0, CancellationToken.None))
        {
            _ = Task.Run(() =>
            {
                try
                {
                    _indice = Construir();
                }
                finally
                {
                    _construyendo.Release();
                }
            }, CancellationToken.None);
        }

        return actual;
    }

    /// <inheritdoc />
    public void Dispose() => _construyendo.Dispose();

    private Indice Construir()
    {
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        var items = _biblioteca.GetItemList(new InternalItemsQuery
        {
            IncludeItemTypes = new[] { BaseItemKind.Movie, BaseItemKind.Series },
            Recursive = true,
            IsVirtualItem = false,
        });

        var porPremio = new Dictionary<string, Dictionary<string, List<TituloEnEdicion>>>(StringComparer.Ordinal);
        foreach (BaseItem item in items)
        {
            foreach (IGrouping<(string Nombre, string Edicion), Premio> g in _premios.PremiosDe(item)
                .Where(p => !string.IsNullOrWhiteSpace(p.Nombre) && !string.IsNullOrWhiteSpace(p.Edicion))
                .GroupBy(p => (p.Nombre, p.Edicion)))
            {
                if (!porPremio.TryGetValue(g.Key.Nombre, out Dictionary<string, List<TituloEnEdicion>>? ediciones))
                {
                    ediciones = new Dictionary<string, List<TituloEnEdicion>>(StringComparer.Ordinal);
                    porPremio[g.Key.Nombre] = ediciones;
                }

                if (!ediciones.TryGetValue(g.Key.Edicion, out List<TituloEnEdicion>? titulos))
                {
                    titulos = new List<TituloEnEdicion>();
                    ediciones[g.Key.Edicion] = titulos;
                }

                titulos.Add(new TituloEnEdicion(item.Id, g.ToList(), item));
            }
        }

        var indice = new Indice(DateTime.UtcNow, porPremio);
        int nEdiciones = porPremio.Sum(p => p.Value.Count);
        _log.IndiceConstruido(porPremio.Count, nEdiciones, items.Count, reloj.ElapsedMilliseconds);
        return indice;
    }
}
