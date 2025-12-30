using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace NotificationEngine.Domain.Entities;

/// <summary>
/// Representa uma mensagem de notificação no sistema.
/// Cada mensagem tem um UUID único pra evitar duplicatas em retries.
/// </summary>
public class NotificationMessage
{
    [BsonId]
    [BsonRepresentation(BsonType.String)]
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Destinatário da notificação (email, telefone, device token, etc)
    /// </summary>
    public string Recipient { get; set; } = string.Empty;

    /// <summary>
    /// Canal de entrega (Email, SMS, Push, Webhook)
    /// </summary>
    public NotificationChannel Channel { get; set; }

    /// <summary>
    /// ID do template a ser usado na renderização
    /// </summary>
    public string TemplateId { get; set; } = string.Empty;

    /// <summary>
    /// Variáveis dinâmicas pro template (userName, orderId, etc)
    /// </summary>
    public Dictionary<string, object> Variables { get; set; } = new();

    /// <summary>
    /// Prioridade da mensagem - workers consomem High primeiro
    /// </summary>
    public NotificationPriority Priority { get; set; } = NotificationPriority.Medium;

    /// <summary>
    /// Quando a mensagem deve ser enviada (null = agora)
    /// </summary>
    public DateTimeOffset? ScheduledAt { get; set; }

    /// <summary>
    /// Status atual da mensagem
    /// </summary>
    public NotificationStatus Status { get; set; } = NotificationStatus.Pending;

    /// <summary>
    /// Número de tentativas de envio
    /// </summary>
    public int AttemptCount { get; set; } = 0;

    /// <summary>
    /// Última mensagem de erro (se houver)
    /// </summary>
    public string? LastError { get; set; }

    /// <summary>
    /// Quando a mensagem foi criada
    /// </summary>
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Quando foi enviada com sucesso (se foi)
    /// </summary>
    public DateTimeOffset? DeliveredAt { get; set; }

    /// <summary>
    /// Metadata adicional (correlation IDs, user context, etc)
    /// </summary>
    public Dictionary<string, object> Metadata { get; set; } = new();

    /// <summary>
    /// Marca a mensagem como enviada com sucesso
    /// </summary>
    public void MarkAsDelivered()
    {
        Status = NotificationStatus.Delivered;
        DeliveredAt = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Marca a mensagem como falhada e incrementa tentativas
    /// </summary>
    public void MarkAsFailed(string error)
    {
        Status = NotificationStatus.Failed;
        LastError = error;
        AttemptCount++;
    }

    /// <summary>
    /// Verifica se a mensagem deve ser enviada agora
    /// </summary>
    public bool ShouldSendNow() => ScheduledAt == null || ScheduledAt <= DateTimeOffset.UtcNow;
}