namespace NotificationEngine.Domain.Entities;

/// <summary>
/// Canais de notificação suportados
/// </summary>
public enum NotificationChannel
{
    Email = 1,
    SMS = 2,
    Push = 3,
    Webhook = 4
}

/// <summary>
/// Prioridade da notificação - workers consomem High primeiro
/// </summary>
public enum NotificationPriority
{
    Low = 1,
    Medium = 2,
    High = 3
}

/// <summary>
/// Status da notificação no pipeline
/// </summary>
public enum NotificationStatus
{
    /// <summary>
    /// Aguardando processamento
    /// </summary>
    Pending = 1,
    
    /// <summary>
    /// Sendo processada por um worker
    /// </summary>
    Processing = 2,
    
    /// <summary>
    /// Enviada com sucesso
    /// </summary>
    Delivered = 3,
    
    /// <summary>
    /// Falhou após todas as tentativas
    /// </summary>
    Failed = 4,
    
    /// <summary>
    /// Agendada para envio futuro
    /// </summary>
    Scheduled = 5,
    
    /// <summary>
    /// Cancelada pelo usuário/sistema
    /// </summary>
    Cancelled = 6
}