using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Prestamos.Application.Auth;

namespace Prestamos.Infrastructure.Correo;

internal sealed partial class ColaCorreo(IEnviadorCorreo enviador, ILogger<ColaCorreo> logger)
    : BackgroundService, IColaCorreo
{
    private readonly Channel<CorreoSaliente> _canal = Channel.CreateBounded<CorreoSaliente>(100);

    public void Encolar(CorreoSaliente correo)
    {
        if (!_canal.Writer.TryWrite(correo))
        {
            ColaLlena(logger);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var correo in _canal.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await enviador.EnviarAsync(correo, stoppingToken);
            }
#pragma warning disable CA1031 // Un fallo de envío no debe detener la cola.
            catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
            {
                // Sin destinatario ni texto: llevan datos personales y el enlace.
                EnvioFallido(logger, ex.GetType().Name);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "No se pudo enviar un correo ({Error}).")]
    private static partial void EnvioFallido(ILogger logger, string error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cola de correo llena: se descartó un envío.")]
    private static partial void ColaLlena(ILogger logger);
}
