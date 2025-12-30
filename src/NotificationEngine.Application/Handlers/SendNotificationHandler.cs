using MediatR;
using Microsoft.Extensions.Logging;
using NotificationEngine.Application.Commands;
using NotificationEngine.Domain.Entities;
using NotificationEngine.Domain.Interfaces;

namespace NotificationEngine.Application.Handlers;

/// <summary>
/// Handler principal para envio de notificações.
/// Implementa o padrão Outbox - salva no DB e deixa workers processarem.
/// </summary>
public class SendNotificationHandler : IRequestHandler<SendNotificationCommand, SendNotificationResult>
{
    private readonly INotificationRepository _notificationRepository;
    private readonly ITemplateRepository _templateRepository;
    private readonly ILogger<SendNotificationHandler> _logger;

    public SendNotificationHandler(
        INotificationRepository notificationRepository,
        ITemplateRepository templateRepository,
        ILogger<SendNotificationHandler> logger)
    {
        _notificationRepository = notificationRepository;
        _templateRepository = templateRepository;
        _logger = logger;
    }

    public async Task<SendNotificationResult> Handle(SendNotificationCommand request, CancellationToken cancellationToken)
    {
        try
        {
            // Valida se o template existe e está ativo
            var template = await _templateRepository.GetByIdAsync(request.TemplateId, cancellationToken);
            if (template == null)
            {
                _logger.LogWarning("Template {TemplateId} não encontrado", request.TemplateId);
                return SendNotificationResult.Failure($"Template '{request.TemplateId}' não encontrado");
            }

            if (!template.IsActive)
            {
                _logger.LogWarning("Template {TemplateId} está inativo", request.TemplateId);
                return SendNotificationResult.Failure($"Template '{request.TemplateId}' está inativo");
            }

            // Valida se o canal do template bate com o solicitado
            if (template.Channel != request.Channel)
            {
                _logger.LogWarning("Template {TemplateId} é para canal {TemplateChannel}, mas foi solicitado {RequestChannel}", 
                    request.TemplateId, template.Channel, request.Channel);
                return SendNotificationResult.Failure($"Template é para canal {template.Channel}, mas foi solicitado {request.Channel}");
            }

            // Valida variáveis obrigatórias
            if (!template.ValidateVariables(request.Variables))
            {
                var missingVars = template.RequiredVariables.Where(v => !request.Variables.ContainsKey(v)).ToList();
                _logger.LogWarning("Variáveis obrigatórias ausentes para template {TemplateId}: {MissingVars}", 
                    request.TemplateId, string.Join(", ", missingVars));
                return SendNotificationResult.Failure($"Variáveis obrigatórias ausentes: {string.Join(", ", missingVars)}");
            }

            // Cria a mensagem de notificação
            var notification = new NotificationMessage
            {
                Recipient = request.Recipient,
                Channel = request.Channel,
                TemplateId = request.TemplateId,
                Variables = request.Variables,
                Priority = request.Priority,
                ScheduledAt = request.ScheduledAt,
                Metadata = request.Metadata,
                Status = request.ScheduledAt.HasValue ? NotificationStatus.Scheduled : NotificationStatus.Pending
            };

            // Salva no MongoDB (padrão Outbox)
            var savedNotification = await _notificationRepository.SaveAsync(notification, cancellationToken);

            _logger.LogInformation("Notificação {NotificationId} criada com sucesso para {Recipient} via {Channel}", 
                savedNotification.Id, request.Recipient, request.Channel);

            return SendNotificationResult.Success(savedNotification.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao processar comando de notificação para {Recipient} via {Channel}", 
                request.Recipient, request.Channel);
            return SendNotificationResult.Failure($"Erro interno: {ex.Message}");
        }
    }
}