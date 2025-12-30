using NotificationEngine.Domain.Entities;

namespace NotificationEngine.Domain.Interfaces;

/// <summary>
/// Repository para templates de notificação
/// </summary>
public interface ITemplateRepository
{
    /// <summary>
    /// Busca template por ID
    /// </summary>
    Task<NotificationTemplate?> GetByIdAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Busca templates por canal
    /// </summary>
    Task<List<NotificationTemplate>> GetByChannelAsync(
        NotificationChannel channel, 
        bool activeOnly = true, 
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista todos os templates
    /// </summary>
    Task<List<NotificationTemplate>> GetAllAsync(
        bool activeOnly = true, 
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Salva ou atualiza um template
    /// </summary>
    Task<NotificationTemplate> SaveAsync(NotificationTemplate template, CancellationToken cancellationToken = default);

    /// <summary>
    /// Remove um template
    /// </summary>
    Task DeleteAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Verifica se um template existe
    /// </summary>
    Task<bool> ExistsAsync(string id, CancellationToken cancellationToken = default);
}