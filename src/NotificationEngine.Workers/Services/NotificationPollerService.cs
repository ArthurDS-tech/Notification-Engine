using MassTransit;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NotificationEngine.Application.Services;
using NotificationEngine.Domain.Entities;
using NotificationEngine.Workers.Messages;

namespace NotificationEngine.Workers.Services;

/// <summary>
/// Background service que busca notificações pendentes no MongoDB
/// e injeta nas filas RabbitMQ pra processamento.
/// Implementa o padrão Outbox.
/// </summary>
public class NotificationPollerService : BackgroundService
{
    private readonly NotificationService _notificationService;
    private readonly IBus _bus;
    private readonly WorkerTypeService _workerTypeService;
    private readonly ILogger<NotificationPollerService> _logger;

    public NotificationPollerService(
        NotificationService notificationService,
        IBus bus,
        WorkerTypeService workerTypeService,
        ILogger<NotificationPollerService> logger)
    {
        _notificationService = notificationService;
        _bus = bus;
        _workerTypeService = workerTypeService;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Notification Poller iniciado para canais: {Channels}", 
            string.Join(", ", _workerTypeService.EnabledChannels));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PollAndPublishNotifications(stoppingToken);
                
                // Aguarda antes da próxima iteração
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                // Normal quando o serviço está parando
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro no polling de notificações");
                
                // Aguarda mais tempo em caso de erro pra não floodar logs
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            }
        }

        _logger.LogInformation("Notification Poller finalizado");
    }

    /// <summary>
    /// Busca notificações pendentes e publica nas filas apropriadas
    /// </summary>
    private async Task PollAndPublishNotifications(CancellationToken cancellationToken)
    {
        var channels = GetChannelsToProcess();
        
        foreach (var channel in channels)
        {
            await ProcessChannelNotifications(channel, cancellationToken);
        }
    }

    /// <summary>
    /// Processa notificações de um canal específico
    /// </summary>
    private async Task ProcessChannelNotifications(NotificationChannel channel, CancellationToken cancellationToken)
    {
        try
        {
            // Busca notificações pendentes pra este canal
            var notifications = await _notificationService.GetPendingNotificationsAsync(
                channel, 
                batchSize: 50, // Processa em lotes pra não sobrecarregar
                cancellationToken);

            if (notifications.Count == 0)
                return;

            _logger.LogDebug("Encontradas {Count} notificações pendentes para {Channel}", 
                notifications.Count, channel);

            // Publica cada notificação na fila apropriada
            foreach (var notification in notifications)
            {
                await PublishToQueue(notification, cancellationToken);
            }

            _logger.LogInformation("Publicadas {Count} notificações {Channel} nas filas", 
                notifications.Count, channel);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao processar notificações do canal {Channel}", channel);
        }
    }

    /// <summary>
    /// Publica uma notificação na fila apropriada baseada no canal
    /// </summary>
    private async Task PublishToQueue(NotificationMessage notification, CancellationToken cancellationToken)
    {
        var message = new ProcessNotificationMessage
        {
            NotificationId = notification.Id,
            Channel = notification.Channel,
            Priority = notification.Priority,
            CreatedAt = notification.CreatedAt
        };

        // Determina a fila baseada no canal
        var queueName = notification.Channel switch
        {
            NotificationChannel.Email => "email-notifications",
            NotificationChannel.SMS => "sms-notifications",
            NotificationChannel.Push => "push-notifications",
            NotificationChannel.Webhook => "webhook-notifications",
            _ => throw new ArgumentException($"Canal não suportado: {notification.Channel}")
        };

        // Publica na fila com prioridade
        await _bus.Publish(message, context =>
        {
            context.SetPriority((byte)notification.Priority); // High = 3, Medium = 2, Low = 1
        }, cancellationToken);

        _logger.LogDebug("Notificação {NotificationId} publicada na fila {Queue}", 
            notification.Id, queueName);
    }

    /// <summary>
    /// Retorna os canais que este worker deve processar
    /// </summary>
    private List<NotificationChannel> GetChannelsToProcess()
    {
        if (_workerTypeService.EnabledChannels.Contains("All"))
        {
            return Enum.GetValues<NotificationChannel>().ToList();
        }

        var channels = new List<NotificationChannel>();
        
        foreach (var channelName in _workerTypeService.EnabledChannels)
        {
            if (Enum.TryParse<NotificationChannel>(channelName, true, out var channel))
            {
                channels.Add(channel);
            }
        }

        return channels;
    }
}