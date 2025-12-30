using NotificationEngine.Domain.Entities;

namespace NotificationEngine.Domain.Interfaces;

/// <summary>
/// Repository para operações com notificações no MongoDB
/// </summary>
public interface INotificationRepository
{
    /// <summary>
    /// Salva uma nova notificação (padrão Outbox)
    /// </summary>
    Task<NotificationMessage> SaveAsync(NotificationMessage message, CancellationToken cancellationToken = default);

    /// <summary>
    /// Busca notificação por ID
    /// </summary>
    Task<NotificationMessage?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Busca notificações pendentes para processamento
    /// Ordena por prioridade (High primeiro) e data de criação
    /// </summary>
    Task<List<NotificationMessage>> GetPendingAsync(
        NotificationChannel? channel = null, 
        int limit = 100, 
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Busca notificações agendadas que devem ser enviadas agora
    /// </summary>
    Task<List<NotificationMessage>> GetScheduledForNowAsync(
        int limit = 100, 
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atualiza o status de uma notificação
    /// </summary>
    Task UpdateStatusAsync(
        Guid id, 
        NotificationStatus status, 
        string? error = null, 
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Marca notificação como entregue
    /// </summary>
    Task MarkAsDeliveredAsync(
        Guid id, 
        string? externalId = null, 
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Busca notificações falhadas para reprocessamento
    /// </summary>
    Task<List<NotificationMessage>> GetFailedForRetryAsync(
        int maxAttempts = 3, 
        TimeSpan retryAfter = default, 
        int limit = 100, 
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Estatísticas para o dashboard
    /// </summary>
    Task<NotificationStats> GetStatsAsync(
        DateTimeOffset? from = null, 
        DateTimeOffset? to = null, 
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Estatísticas de notificações para o dashboard
/// </summary>
public class NotificationStats
{
    public int TotalPending { get; set; }
    public int TotalProcessing { get; set; }
    public int TotalDelivered { get; set; }
    public int TotalFailed { get; set; }
    public int TotalScheduled { get; set; }
    
    /// <summary>
    /// Stats por canal
    /// </summary>
    public Dictionary<NotificationChannel, ChannelStats> ByChannel { get; set; } = new();
    
    /// <summary>
    /// Stats por prioridade
    /// </summary>
    public Dictionary<NotificationPriority, int> ByPriority { get; set; } = new();
}

public class ChannelStats
{
    public int Pending { get; set; }
    public int Delivered { get; set; }
    public int Failed { get; set; }
    public double SuccessRate => Delivered + Failed > 0 ? (double)Delivered / (Delivered + Failed) * 100 : 0;
}