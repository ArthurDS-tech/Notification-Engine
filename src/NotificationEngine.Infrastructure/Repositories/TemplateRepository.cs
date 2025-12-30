using MongoDB.Driver;
using NotificationEngine.Domain.Entities;
using NotificationEngine.Domain.Interfaces;

namespace NotificationEngine.Infrastructure.Repositories;

/// <summary>
/// Repository MongoDB para templates de notificação.
/// Permite que admins editem templates sem deploy.
/// </summary>
public class TemplateRepository : ITemplateRepository
{
    private readonly IMongoCollection<NotificationTemplate> _collection;

    public TemplateRepository(IMongoDatabase database)
    {
        _collection = database.GetCollection<NotificationTemplate>("templates");
        
        // Cria indexes básicos
        CreateIndexesAsync().GetAwaiter().GetResult();
    }

    public async Task<NotificationTemplate?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        return await _collection.Find(x => x.Id == id).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<NotificationTemplate>> GetByChannelAsync(
        NotificationChannel channel, 
        bool activeOnly = true, 
        CancellationToken cancellationToken = default)
    {
        var filter = Builders<NotificationTemplate>.Filter.Eq(x => x.Channel, channel);
        
        if (activeOnly)
        {
            filter &= Builders<NotificationTemplate>.Filter.Eq(x => x.IsActive, true);
        }

        return await _collection
            .Find(filter)
            .SortBy(x => x.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<NotificationTemplate>> GetAllAsync(
        NotificationChannel? channel = null,
        bool activeOnly = true, 
        CancellationToken cancellationToken = default)
    {
        var filter = activeOnly 
            ? Builders<NotificationTemplate>.Filter.Eq(x => x.IsActive, true)
            : Builders<NotificationTemplate>.Filter.Empty;

        if (channel.HasValue)
        {
            filter &= Builders<NotificationTemplate>.Filter.Eq(x => x.Channel, channel.Value);
        }

        return await _collection
            .Find(filter)
            .SortBy(x => x.Channel)
            .ThenBy(x => x.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<NotificationTemplate> SaveAsync(NotificationTemplate template, CancellationToken cancellationToken = default)
    {
        template.UpdatedAt = DateTimeOffset.UtcNow;
        
        var options = new ReplaceOptions { IsUpsert = true };
        await _collection.ReplaceOneAsync(
            x => x.Id == template.Id, 
            template, 
            options, 
            cancellationToken);
        
        return template;
    }

    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        await _collection.DeleteOneAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<bool> ExistsAsync(string id, CancellationToken cancellationToken = default)
    {
        var count = await _collection.CountDocumentsAsync(x => x.Id == id, cancellationToken: cancellationToken);
        return count > 0;
    }

    /// <summary>
    /// Cria indexes básicos pra performance
    /// </summary>
    private async Task CreateIndexesAsync()
    {
        var indexKeys = Builders<NotificationTemplate>.IndexKeys;
        
        // Index por canal e status ativo
        await _collection.Indexes.CreateOneAsync(new CreateIndexModel<NotificationTemplate>(
            indexKeys.Ascending(x => x.Channel).Ascending(x => x.IsActive),
            new CreateIndexOptions { Name = "channel_active" }
        ));
    }
}