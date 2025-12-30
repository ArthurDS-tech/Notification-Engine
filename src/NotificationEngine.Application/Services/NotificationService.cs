using Microsoft.Extensions.Logging;
using NotificationEngine.Domain.Entities;
using NotificationEngine.Domain.Interfaces;

namespace NotificationEngine.Application.Services;

/// <summary>
/// Serviço principal para processamento de notificações pelos workers.
/// Orquestra template engine + providers + retry logic.
/// </summary>
public class NotificationService
{
    private readonly ITemplateRepository _templateRepository;
    private readonly ITemplateEngine _templateEngine;
    private readonly INotificationRepository _notificationRepository;
    private readonly IEnumerable<INotificationProvider> _providers;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        ITemplateRepository templateRepository,
        ITemplateEngine templateEngine,
        INotificationRepository notificationRepository,
        IEnumerable<INotificationProvider> providers,
        ILogger<NotificationService> logger)
    {
        _templateRepository = templateRepository;
        _templateEngine = templateEngine;
        _notificationRepository = notificationRepository;
        _providers = providers;
        _logger = logger;
    }

    /// <summary>
    /// Processa uma notificação completa: renderiza template + envia via provider
    /// </summary>
    public async Task<bool> ProcessNotificationAsync(NotificationMessage message, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Processando notificação {NotificationId} para {Recipient} via {Channel}", 
                message.Id, message.Recipient, message.Channel);

            // Marca como processando
            await _notificationRepository.UpdateStatusAsync(message.Id, NotificationStatus.Processing, cancellationToken: cancellationToken);

            // Busca o template
            var template = await _templateRepository.GetByIdAsync(message.TemplateId, cancellationToken);
            if (template == null)
            {
                var error = $"Template {message.TemplateId} não encontrado";
                _logger.LogError(error);
                await _notificationRepository.UpdateStatusAsync(message.Id, NotificationStatus.Failed, error, cancellationToken);
                return false;
            }

            // Renderiza o template
            var renderedContent = await _templateEngine.RenderAsync(template, message.Variables, cancellationToken);

            // Busca o provider apropriado
            var provider = _providers.FirstOrDefault(p => p.Channel == message.Channel);
            if (provider == null)
            {
                var error = $"Provider para canal {message.Channel} não encontrado";
                _logger.LogError(error);
                await _notificationRepository.UpdateStatusAsync(message.Id, NotificationStatus.Failed, error, cancellationToken);
                return false;
            }

            // Envia via provider
            var result = await provider.SendAsync(message, renderedContent, cancellationToken);

            if (result.IsSuccess)
            {
                await _notificationRepository.MarkAsDeliveredAsync(message.Id, result.ExternalId, cancellationToken);
                _logger.LogInformation("Notificação {NotificationId} enviada com sucesso! 🎉", message.Id);
                return true;
            }
            else
            {
                message.MarkAsFailed(result.ErrorMessage ?? "Erro desconhecido");
                await _notificationRepository.UpdateStatusAsync(message.Id, NotificationStatus.Failed, result.ErrorMessage, cancellationToken);
                _logger.LogWarning("Falha ao enviar notificação {NotificationId}: {Error}", message.Id, result.ErrorMessage);
                return false;
            }
        }
        catch (Exception ex)
        {
            var error = $"Erro inesperado ao processar notificação: {ex.Message}";
            _logger.LogError(ex, error);
            await _notificationRepository.UpdateStatusAsync(message.Id, NotificationStatus.Failed, error, cancellationToken);
            return false;
        }
    }

    /// <summary>
    /// Busca notificações pendentes para um canal específico
    /// </summary>
    public async Task<List<NotificationMessage>> GetPendingNotificationsAsync(
        NotificationChannel channel, 
        int batchSize = 10, 
        CancellationToken cancellationToken = default)
    {
        return await _notificationRepository.GetPendingAsync(channel, batchSize, cancellationToken);
    }

    /// <summary>
    /// Busca notificações agendadas que devem ser enviadas agora
    /// </summary>
    public async Task<List<NotificationMessage>> GetScheduledNotificationsAsync(
        int batchSize = 10, 
        CancellationToken cancellationToken = default)
    {
        return await _notificationRepository.GetScheduledForNowAsync(batchSize, cancellationToken);
    }

    /// <summary>
    /// Reprocessa notificações falhadas (para DLQ)
    /// </summary>
    public async Task<List<NotificationMessage>> GetFailedForRetryAsync(
        int maxAttempts = 3, 
        TimeSpan? retryAfter = null, 
        int batchSize = 10, 
        CancellationToken cancellationToken = default)
    {
        var retryDelay = retryAfter ?? TimeSpan.FromMinutes(30); // Default: retry após 30min
        return await _notificationRepository.GetFailedForRetryAsync(maxAttempts, retryDelay, batchSize, cancellationToken);
    }
}