using MassTransit;
using Microsoft.Extensions.Logging;
using NotificationEngine.Application.Services;
using NotificationEngine.Workers.Messages;
using Quartz;

namespace NotificationEngine.Workers.Jobs;

/// <summary>
/// Job Quartz que processa notificações agendadas.
/// Roda a cada minuto e move notificações que chegaram na hora pras filas.
/// </summary>
[DisallowConcurrentExecution] // Evita execuções sobrepostas
public class ScheduledNotificationJob : IJob
{
    private readonly NotificationService _notificationService;
    private readonly IBus _bus;
    private readonly ILogger<ScheduledNotificationJob> _logger;

    public ScheduledNotificationJob(
        NotificationService notificationService,
        IBus bus,
        ILogger<ScheduledNotificationJob> logger)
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
            _logger.LogDebug("Iniciando processamento de notificações agendadas");

            // Busca notificações que devem ser enviadas agora
            var scheduledNotifications = await _notificationService.GetScheduledNotificationsAsync(
                batchSize: 100, 
                cancellationToken);

            if (scheduledNotifications.Count == 0)
            {
                _logger.LogDebug("Nenhuma notificação agendada encontrada");
                return;
            }

            _logger.LogInformation("Processando {Count} notificações agendadas", scheduledNotifications.Count);

            // Publica cada notificação na fila apropriada
            foreach (var notification in scheduledNotifications)
            {
                await PublishToQueue(notification, cancellationToken);
            }

            _logger.LogInformation("✅ {Count} notificações agendadas publicadas nas filas", 
                scheduledNotifications.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Erro ao processar notificações agendadas");
            throw; // Re-throw pra Quartz saber que falhou
        }
    }

    /// <summary>
    /// Publica uma notificação agendada na fila apropriada
    /// </summary>
    private async Task PublishToQueue(Domain.Entities.NotificationMessage notification, CancellationToken cancellationToken)
    {
        var message = new ProcessNotificationMessage
        {
            NotificationId = notification.Id,
            Channel = notification.Channel,
            Priority = notification.Priority,
            CreatedAt = notification.CreatedAt
        };

        // Publica na fila com prioridade
        await _bus.Publish(message, context =>
        {
            context.SetPriority((byte)notification.Priority);
        }, cancellationToken);

        _logger.LogDebug("Notificação agendada {NotificationId} publicada na fila {Channel}", 
            notification.Id, notification.Channel);
    }
}