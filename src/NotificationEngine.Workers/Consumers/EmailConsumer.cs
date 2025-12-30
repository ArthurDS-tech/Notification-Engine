using MassTransit;
using Microsoft.Extensions.Logging;
using NotificationEngine.Application.Services;
using NotificationEngine.Domain.Entities;
using NotificationEngine.Domain.Interfaces;
using NotificationEngine.Workers.Messages;

namespace NotificationEngine.Workers.Consumers;

/// <summary>
/// Consumer MassTransit pra processar notificações de email.
/// Cada consumer roda em paralelo pra escalar independentemente.
/// </summary>
public class EmailConsumer : IConsumer<ProcessNotificationMessage>
{
    private readonly NotificationService _notificationService;
    private readonly INotificationRepository _notificationRepository;
    private readonly ILogger<EmailConsumer> _logger;

    public EmailConsumer(
        NotificationService notificationService,
        INotificationRepository notificationRepository,
        ILogger<EmailConsumer> logger)
    {
        _notificationService = notificationService;
        _notificationRepository = notificationRepository;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<ProcessNotificationMessage> context)
    {
        var message = context.Message;
        
        // Valida se é realmente um email
        if (message.Channel != NotificationChannel.Email)
        {
            _logger.LogWarning("Mensagem {NotificationId} não é de email, ignorando", message.NotificationId);
            return;
        }

        try
        {
            _logger.LogInformation("📧 Processando email {NotificationId}", message.NotificationId);

            // Busca a notificação completa no MongoDB
            var notification = await _notificationRepository.GetByIdAsync(message.NotificationId, context.CancellationToken);
            
            if (notification == null)
            {
                _logger.LogWarning("Notificação {NotificationId} não encontrada no MongoDB", message.NotificationId);
                return;
            }

            // Verifica se ainda está pendente (pode ter sido processada por outro worker)
            if (notification.Status != NotificationStatus.Pending)
            {
                _logger.LogDebug("Notificação {NotificationId} já foi processada (status: {Status})", 
                    message.NotificationId, notification.Status);
                return;
            }

            // Processa a notificação
            var success = await _notificationService.ProcessNotificationAsync(notification, context.CancellationToken);

            if (success)
            {
                _logger.LogInformation("✅ Email {NotificationId} enviado com sucesso!", message.NotificationId);
            }
            else
            {
                _logger.LogWarning("❌ Falha ao enviar email {NotificationId}", message.NotificationId);
                
                // MassTransit vai retentar automaticamente baseado na configuração
                throw new InvalidOperationException($"Falha ao processar email {message.NotificationId}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro inesperado ao processar email {NotificationId}", message.NotificationId);
            
            // Re-throw pra MassTransit lidar com retry/DLQ
            throw;
        }
    }
}