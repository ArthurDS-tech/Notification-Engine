using MassTransit;
using Microsoft.Extensions.Logging;
using NotificationEngine.Application.Services;
using NotificationEngine.Domain.Entities;
using NotificationEngine.Domain.Interfaces;
using NotificationEngine.Workers.Messages;

namespace NotificationEngine.Workers.Consumers;

/// <summary>
/// Consumer pra processar SMS via Twilio.
/// Mais conservador com retries porque SMS custa dinheiro.
/// </summary>
public class SmsConsumer : IConsumer<ProcessNotificationMessage>
{
    private readonly NotificationService _notificationService;
    private readonly INotificationRepository _notificationRepository;
    private readonly ILogger<SmsConsumer> _logger;

    public SmsConsumer(
        NotificationService notificationService,
        INotificationRepository notificationRepository,
        ILogger<SmsConsumer> logger)
    {
        _notificationService = notificationService;
        _notificationRepository = notificationRepository;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<ProcessNotificationMessage> context)
    {
        var message = context.Message;
        
        if (message.Channel != NotificationChannel.SMS)
        {
            _logger.LogWarning("Mensagem {NotificationId} não é SMS, ignorando", message.NotificationId);
            return;
        }

        try
        {
            _logger.LogInformation("📱 Processando SMS {NotificationId}", message.NotificationId);

            var notification = await _notificationRepository.GetByIdAsync(message.NotificationId, context.CancellationToken);
            
            if (notification == null)
            {
                _logger.LogWarning("Notificação {NotificationId} não encontrada", message.NotificationId);
                return;
            }

            if (notification.Status != NotificationStatus.Pending)
            {
                _logger.LogDebug("SMS {NotificationId} já processado (status: {Status})", 
                    message.NotificationId, notification.Status);
                return;
            }

            // Validação extra pra SMS - verifica se não é horário inadequado
            if (IsInappropriateTimeForSms())
            {
                _logger.LogInformation("Horário inadequado pra SMS, reagendando {NotificationId}", message.NotificationId);
                
                // Reagenda pra próximo horário apropriado (8h da manhã)
                var nextAppropriateTime = GetNextAppropriateTime();
                await _notificationRepository.UpdateStatusAsync(
                    notification.Id, 
                    NotificationStatus.Scheduled, 
                    cancellationToken: context.CancellationToken);
                
                // TODO: Implementar reagendamento no Quartz
                return;
            }

            var success = await _notificationService.ProcessNotificationAsync(notification, context.CancellationToken);

            if (success)
            {
                _logger.LogInformation("✅ SMS {NotificationId} enviado com sucesso!", message.NotificationId);
            }
            else
            {
                _logger.LogWarning("❌ Falha ao enviar SMS {NotificationId}", message.NotificationId);
                throw new InvalidOperationException($"Falha ao processar SMS {message.NotificationId}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao processar SMS {NotificationId}", message.NotificationId);
            throw;
        }
    }

    /// <summary>
    /// Verifica se é horário apropriado pra enviar SMS (não manda à meia-noite!)
    /// </summary>
    private bool IsInappropriateTimeForSms()
    {
        var now = DateTime.Now;
        var hour = now.Hour;
        
        // Não envia SMS entre 22h e 8h
        return hour >= 22 || hour < 8;
    }

    /// <summary>
    /// Calcula próximo horário apropriado pra SMS
    /// </summary>
    private DateTimeOffset GetNextAppropriateTime()
    {
        var now = DateTimeOffset.Now;
        var nextMorning = now.Date.AddDays(1).AddHours(8); // 8h da manhã do próximo dia
        
        // Se ainda é hoje e antes das 22h, pode enviar às 8h de hoje
        if (now.Hour < 8)
        {
            nextMorning = now.Date.AddHours(8);
        }
        
        return nextMorning;
    }
}