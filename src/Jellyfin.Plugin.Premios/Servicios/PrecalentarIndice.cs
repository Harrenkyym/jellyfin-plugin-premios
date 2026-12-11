using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;

namespace Jellyfin.Plugin.Premios.Servicios;

/// <summary>
/// Construye el índice de premios poco después de arrancar Jellyfin, para que nadie tenga que esperarlo
/// la primera vez que abre la vista de premios.
/// </summary>
public sealed class PrecalentarIndice : IHostedService, IDisposable
{
    private static readonly TimeSpan Espera = TimeSpan.FromMinutes(2);

    private readonly IndicePremios _indice;
    private CancellationTokenSource? _parar;

    /// <summary>
    /// Initializes a new instance of the <see cref="PrecalentarIndice"/> class.
    /// </summary>
    /// <param name="indice">Índice de premios.</param>
    public PrecalentarIndice(IndicePremios indice)
    {
        _indice = indice;
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _parar = new CancellationTokenSource();
        CancellationToken t = _parar.Token;
        _ = Task.Run(
            async () =>
            {
                try
                {
                    await Task.Delay(Espera, t).ConfigureAwait(false);
                    await _indice.ObtenerAsync(t).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // Jellyfin se está parando.
                }
            },
            CancellationToken.None);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public void Dispose() => _parar?.Dispose();

    /// <inheritdoc />
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_parar is not null)
        {
            await _parar.CancelAsync().ConfigureAwait(false);
            _parar.Dispose();
            _parar = null;
        }
    }
}
