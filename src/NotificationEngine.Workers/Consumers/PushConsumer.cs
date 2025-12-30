using MassTransit;
using Microsoft.Extensions.Logging;
using NotificationEngine.Application.Services;
using NotificationEngine.Domain.Entities;
using NotificationEngine.Domain.Interfaces;
using NotificationEngine.Workers.Messages;

namespace NotificationEngine.Workers.Consumers;

/// <summary>
/// Consumer pra push notifications via Firebase.
/// Processa rapidamente porque push é instantâneo.
/// </summary>
public class PushConsumer : IConsumer<ProcessNotificationMessage>
{
    private readonly NotificationService _notificationService;
    private readonly INotificationRepository _notificationRepository;
    private readonly ILogger<PushConsumer> _logger;

    public PushConsumer(
        NotificationService notificationService,
        INotificationRepository notificationRepository,
        ILogger<PushConsumer> logger)
    {
        _notificationService = notificationService;
        _notificationRepository = notificationRepository;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<ProcessNotificationMessage> context)
    {
        var message = context.Message;
        
        if (message.Channel != NotificationChannel.Push)
        {
            _logger.LogWarning("Mensagem {NotificationId} não é push, ignorando", message.NotificationId);
            return;
        }

        try
        {
            _logger.LogInformation("🔔 Processando push {NotificationId}", message.NotificationId);

            var notification = await _notificationRepository.GetByIdAsync(message.NotificationId, context.CancellationToken);
            
            if (notification == null)
            {
                _logger.LogWarning("Notificação {NotificationId} não encontrada", message.NotificationId);
                return;
            }

            if (notification.Status != NotificationStatus.Pending)
            {
                _logger.LogDebug("Push {NotificationId} já processado (status: {Status})", 
                    message.NotificationId, notification.Status);
                return;
            }

            // Validação específica pra push - verifica se device token é válido
            if (!IsValidDeviceToken(notification.Recipient))
            {
                _logger.LogWarning("Device token inválido para {NotificationId}: {Token}", 
                    message.NotificationId, notification.Recipient);
                
                await _notificationRepository.UpdateStatusAsync(
                    notification.Id, 
                    NotificationStatus.Failed, 
                    "Device token inválido", 
                    context.CancellationToken);
                return;
            }

            var success = await _notificationService.ProcessNotificationAsync(notification, context.CancellationToken);

            if (success)
            {
                _logger.LogInformation("✅ Push {NotificationId} enviado com sucesso!", message.NotificationId);
            }
            else
            {
                _logger.LogWarning("❌ Falha ao enviar push {NotificationId}", message.NotificationId);
                throw new InvalidOperationException($"Falha ao processar push {message.NotificationId}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao processar push {NotificationId}", message.NotificationId);
            throw;
        }
    }

    /// <summary>
    /// Validação básica de device token Firebase
    /// </summary>
    private bool IsValidDeviceToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return false;

        // Device tokens Firebase têm formato específico
        // Simplificado: deve ter pelo menos 140 chars e ser alfanumérico
        return token.Length >= 140 && 
               token.All(c => char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == ':');
    }
}