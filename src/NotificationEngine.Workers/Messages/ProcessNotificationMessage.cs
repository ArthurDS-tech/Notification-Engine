using NotificationEngine.Domain.Entities;

namespace NotificationEngine.Workers.Messages;

/// <summary>
/// Mensagem que circula pelas filas RabbitMQ.
/// Contém apenas o ID da notificação - dados completos vêm do MongoDB.
/// </summary>
public class ProcessNotificationMessage
{
    /// <summary>
    /// ID da notificação no MongoDB
    /// </summary>
    public Guid NotificationId { get; set; }

    /// <summary>
    /// Canal da notificação (pra roteamento)
    /// </summary>
    public NotificationChannel Channel { get; set; }

    /// <summary>
    /// Prioridade (pra ordenação nas filas)
    /// </summary>
    public NotificationPriority Priority { get; set; }

    /// <summary>
    /// Quando foi criada (pra debugging)
    /// </summary>
    public DateTimeOffset CreatedAt { get; set; }
}