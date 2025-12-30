using MassTransit;
using Microsoft.Extensions.Logging;
using NotificationEngine.Application.Services;
using NotificationEngine.Workers.Messages;
using Quartz;

namespace NotificationEngine.Workers.Jobs;

/// <summary>
/// Job Quartz que reprocessa notificações falhadas (DLQ).
/// Roda a cada 30 minutos e tenta reenviar notificações que falharam.
/// </summary>
[DisallowConcurrentExecution]
public class RetryFailedNotificationsJob : IJob
{
    private readonly NotificationService _notificationService;
    private readonly IBus _bus;
    private readonly ILogger<RetryFailedNotificationsJob> _logger;

    public RetryFailedNotificationsJob(
        NotificationService notificationService,
        IBus bus,
        ILogger<RetryFailedNotificationsJob> logger)
    {
        _notificationService = notificationService;
        _bus = bus;
        _logger = logger;
    }

    public async Task Execute(IJobExecutionContext context)
    {
        var cancellationToken = context.CancellationToken;
        
        try
        {
            _logger.LogDebug("Iniciando reprocessamento de notificações falhadas");

            // Busca notificações falhadas que podem ser reprocessadas
            var failedNotifications = await _notificationService.GetFailedForRetryAsync(
                maxAttempts: 3, 
                retryAfter: TimeSpan.FromMinutes(30),
                batchSize: 50, 
                cancellationToken);

            if (failedNotifications.Count == 0)
            {
                _logger.LogDebug("Nenhuma notificação falhada para reprocessar");
                return;
            }

            _logger.LogInformation("Reprocessando {Count} notificações falhadas", failedNotifications.Count);

            // Publica cada notificação na fila apropriada para retry
            foreach (var notification in failedNotifications)
            {
                await PublishForRetry(notification, cancellationToken);
            }

            _logger.LogInformation("🔄 {Count} notificações falhadas republicadas para retry", 
                failedNotifications.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Erro ao reprocessar notificações falhadas");
            throw;
        }
    }

    /// <summary>
    /// Publica uma notificação falhada na fila para retry
    /// </summary>
    private async Task PublishForRetry(Domain.Entities.NotificationMessage notification, CancellationToken cancellationToken)
    {
        var message = new ProcessNotificationMessage
        {
            NotificationId = notification.Id,
            Channel = notification.Channel,
            Priority = notification.Priority,
            CreatedAt = notification.CreatedAt
        };

        // Publica na fila com prioridade mais baixa (retry tem menos prioridade)
        var retryPriority = notification.Priority == Domain.Entities.NotificationPriority.High 
            ? Domain.Entities.NotificationPriority.Medium 
            : Domain.Entities.NotificationPriority.Low;

        await _bus.Publish(message, context =>
        {
            context.SetPriority((byte)retryPriority);
            context.Headers.Set("X-Retry-Attempt", notification.AttemptCount.ToString());
        }, cancellationToken);

        _logger.LogDebug("Notificação falhada {NotificationId} (tentativa {Attempt}) republicada para retry", 
            notification.Id, notification.AttemptCount + 1);
    }
}