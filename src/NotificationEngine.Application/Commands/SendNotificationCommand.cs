using MediatR;
using NotificationEngine.Domain.Entities;

namespace NotificationEngine.Application.Commands;

/// <summary>
/// Comando para enviar uma notificação.
/// Este é o ponto de entrada principal do sistema.
/// </summary>
public class SendNotificationCommand : IRequest<SendNotificationResult>
{
    /// <summary>
    /// Destinatário da notificação
    /// </summary>
    public string Recipient { get; set; } = string.Empty;

    /// <summary>
    /// Canal de entrega
    /// </summary>
    public NotificationChannel Channel { get; set; }

    /// <summary>
    /// ID do template a ser usado
    /// </summary>
    public string TemplateId { get; set; } = string.Empty;

    /// <summary>
    /// Variáveis dinâmicas pro template
    /// </summary>
    public Dictionary<string, object> Variables { get; set; } = new();

    /// <summary>
    /// Prioridade da mensagem
    /// </summary>
    public NotificationPriority Priority { get; set; } = NotificationPriority.Medium;

    /// <summary>
    /// Quando enviar (null = agora)
    /// </summary>
    public DateTimeOffset? ScheduledAt { get; set; }

    /// <summary>
    /// Metadata adicional
    /// </summary>
    public Dictionary<string, object> Metadata { get; set; } = new();
}

/// <summary>
/// Resultado do comando de envio
/// </summary>
public class SendNotificationResult
{
    public Guid NotificationId { get; set; }
    public bool IsSuccess { get; set; }
    public string? ErrorMessage { get; set; }

    public static SendNotificationResult Success(Guid notificationId)
    {
        return new SendNotificationResult
        {
            NotificationId = notificationId,
            IsSuccess = true
        };
    }

    public static SendNotificationResult Failure(string errorMessage)
    {
        return new SendNotificationResult
        {
            IsSuccess = false,
            ErrorMessage = errorMessage
        };
    }
}