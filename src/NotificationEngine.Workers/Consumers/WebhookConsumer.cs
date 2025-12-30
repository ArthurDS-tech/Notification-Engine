using MassTransit;
using Microsoft.Extensions.Logging;
using NotificationEngine.Application.Services;
using NotificationEngine.Domain.Entities;
using NotificationEngine.Domain.Interfaces;
using NotificationEngine.Workers.Messages;

namespace NotificationEngine.Workers.Consumers;

/// <summary>
/// Consumer pra webhooks HTTP.
/// Mais tolerante a falhas porque APIs externas podem ser instáveis.
/// </summary>
public class WebhookConsumer : IConsumer<ProcessNotificationMessage>
{
    private readonly NotificationService _notificationService;
    private readonly INotificationRepository _notificationRepository;
    private readonly ILogger<WebhookConsumer> _logger;

    public WebhookConsumer(
        NotificationService notificationService,
        INotificationRepository notificationRepository,
        ILogger<WebhookConsumer> logger)
    {
        _notificationService = notificationService;
        _notificationRepository = notificationRepository;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<ProcessNotificationMessage> context)
    {
        var message = context.Message;
        
        if (message.Channel != NotificationChannel.Webhook)
        {
            _logger.LogWarning("Mensagem {NotificationId} não é webhook, ignorando", message.NotificationId);
            return;
        }

        try
        {
            _logger.LogInformation("🌐 Processando webhook {NotificationId}", message.NotificationId);

            var notification = await _notificationRepository.GetByIdAsync(message.NotificationId, context.CancellationToken);
            
            if (notification == null)
            {
                _logger.LogWarning("Notificação {NotificationId} não encontrada", message.NotificationId);
                return;
            }

            if (notification.Status != NotificationStatus.Pending)
            {
                _logger.LogDebug("Webhook {NotificationId} já processado (status: {Status})", 
                    message.NotificationId, notification.Status);
                return;
            }

            // Log extra pra webhooks porque são mais complexos de debugar
            _logger.LogInformation("Enviando webhook para URL: {Url}", notification.Recipient);

            var success = await _notificationService.ProcessNotificationAsync(notification, context.CancellationToken);

            if (success)
            {
                _logger.LogInformation("✅ Webhook {NotificationId} enviado com sucesso para {Url}!", 
                    message.NotificationId, notification.Recipient);
            }
            else
            {
                _logger.LogWarning("❌ Falha ao enviar webhook {NotificationId} para {Url}", 
                    message.NotificationId, notification.Recipient);
                
                // Webhooks têm retry mais agressivo porque APIs podem estar temporariamente indisponíveis
                throw new InvalidOperationException($"Falha ao processar webhook {message.NotificationId}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao processar webhook {NotificationId}", message.NotificationId);
            throw;
        }
    }
}