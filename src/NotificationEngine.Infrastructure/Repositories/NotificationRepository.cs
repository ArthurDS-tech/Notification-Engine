using MongoDB.Driver;
using NotificationEngine.Domain.Entities;
using NotificationEngine.Domain.Interfaces;

namespace NotificationEngine.Infrastructure.Repositories;

/// <summary>
/// Implementação MongoDB do repository de notificações.
/// Usa indexes otimizados pra queries de workers.
/// </summary>
public class NotificationRepository : INotificationRepository
{
    private readonly IMongoCollection<NotificationMessage> _collection;

    public NotificationRepository(IMongoDatabase database)
    {
        _collection = database.GetCollection<NotificationMessage>("notifications");
        
        // Cria indexes na primeira execução pra performance
        CreateIndexesAsync().GetAwaiter().GetResult();
    }

    public async Task<NotificationMessage> SaveAsync(NotificationMessage message, CancellationToken cancellationToken = default)
    {
        await _collection.InsertOneAsync(message, cancellationToken: cancellationToken);
        return message;
    }

    public async Task<NotificationMessage?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _collection.Find(x => x.Id == id).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<NotificationMessage>> GetPendingAsync(
        NotificationChannel? channel = null, 
        int limit = 100, 
        CancellationToken cancellationToken = default)
    {
        var filter = Builders<NotificationMessage>.Filter.Eq(x => x.Status, NotificationStatus.Pending);
        
        if (channel.HasValue)
        {
            filter &= Builders<NotificationMessage>.Filter.Eq(x => x.Channel, channel.Value);
        }

        // Ordena por prioridade (High primeiro) e depois por data de criação
        var sort = Builders<NotificationMessage>.Sort
            .Descending(x => x.Priority)
            .Ascending(x => x.CreatedAt);

        return await _collection
            .Find(filter)
            .Sort(sort)
            .Limit(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<NotificationMessage>> GetScheduledForNowAsync(
        int limit = 100, 
        CancellationToken cancellationToken = default)
    {
        var filter = Builders<NotificationMessage>.Filter.And(
            Builders<NotificationMessage>.Filter.Eq(x => x.Status, NotificationStatus.Scheduled),
            Builders<NotificationMessage>.Filter.Lte(x => x.ScheduledAt, DateTimeOffset.UtcNow)
        );

        var sort = Builders<NotificationMessage>.Sort
            .Descending(x => x.Priority)
            .Ascending(x => x.ScheduledAt);

        return await _collection
            .Find(filter)
            .Sort(sort)
            .Limit(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task UpdateStatusAsync(
        Guid id, 
        NotificationStatus status, 
        string? error = null, 
        CancellationToken cancellationToken = default)
    {
        var update = Builders<NotificationMessage>.Update.Set(x => x.Status, status);
        
        if (!string.IsNullOrEmpty(error))
        {
            update = update
                .Set(x => x.LastError, error)
                .Inc(x => x.AttemptCount, 1);
        }

        await _collection.UpdateOneAsync(
            x => x.Id == id, 
            update, 
            cancellationToken: cancellationToken);
    }

    public async Task MarkAsDeliveredAsync(
        Guid id, 
        string? externalId = null, 
        CancellationToken cancellationToken = default)
    {
        var update = Builders<NotificationMessage>.Update
            .Set(x => x.Status, NotificationStatus.Delivered)
            .Set(x => x.DeliveredAt, DateTimeOffset.UtcNow);

        if (!string.IsNullOrEmpty(externalId))
        {
            update = update.Set("Metadata.ExternalId", externalId);
        }

        await _collection.UpdateOneAsync(
            x => x.Id == id, 
            update, 
            cancellationToken: cancellationToken);
    }

    public async Task<List<NotificationMessage>> GetFailedForRetryAsync(
        int maxAttempts = 3, 
        TimeSpan retryAfter = default, 
        int limit = 100, 
        CancellationToken cancellationToken = default)
    {
        if (retryAfter == default)
            retryAfter = TimeSpan.FromMinutes(30);

        var cutoffTime = DateTimeOffset.UtcNow.Subtract(retryAfter);

        var filter = Builders<NotificationMessage>.Filter.And(
            Builders<NotificationMessage>.Filter.Eq(x => x.Status, NotificationStatus.Failed),
            Builders<NotificationMessage>.Filter.Lt(x => x.AttemptCount, maxAttempts),
            Builders<NotificationMessage>.Filter.Lt(x => x.CreatedAt, cutoffTime)
        );

        return await _collection
            .Find(filter)
            .Limit(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<NotificationStats> GetStatsAsync(
        DateTimeOffset? from = null, 
        DateTimeOffset? to = null, 
        CancellationToken cancellationToken = default)
    {
        var filter = Builders<NotificationMessage>.Filter.Empty;
        
        if (from.HasValue)
            filter &= Builders<NotificationMessage>.Filter.Gte(x => x.CreatedAt, from.Value);
        
        if (to.HasValue)
            filter &= Builders<NotificationMessage>.Filter.Lte(x => x.CreatedAt, to.Value);

        // Agregação pra contar por status
        var pipeline = new[]
        {
            new BsonDocument("$match", filter.Render(_collection.DocumentSerializer, _collection.Settings.SerializerRegistry)),
            new BsonDocument("$group", new BsonDocument
            {
                { "_id", new BsonDocument { { "status", "$Status" }, { "channel", "$Channel" } } },
                { "count", new BsonDocument("$sum", 1) }
            })
        };

        var results = await _collection.Aggregate<BsonDocument>(pipeline).ToListAsync(cancellationToken);
        
        var stats = new NotificationStats();
        
        foreach (var result in results)
        {
            var id = result["_id"].AsBsonDocument;
            var status = (NotificationStatus)id["status"].AsInt32;
            var channel = (NotificationChannel)id["channel"].AsInt32;
            var count = result["count"].AsInt32;

            // Atualiza totais
            switch (status)
            {
                case NotificationStatus.Pending:
                    stats.TotalPending += count;
                    break;
                case NotificationStatus.Processing:
                    stats.TotalProcessing += count;
                    break;
                case NotificationStatus.Delivered:
                    stats.TotalDelivered += count;
                    break;
                case NotificationStatus.Failed:
                    stats.TotalFailed += count;
                    break;
                case NotificationStatus.Scheduled:
                    stats.TotalScheduled += count;
                    break;
            }

            // Atualiza stats por canal
            if (!stats.ByChannel.ContainsKey(channel))
                stats.ByChannel[channel] = new ChannelStats();

            switch (status)
            {
                case NotificationStatus.Delivered:
                    stats.ByChannel[channel].Delivered += count;
                    break;
                case NotificationStatus.Failed:
                    stats.ByChannel[channel].Failed += count;
                    break;
                case NotificationStatus.Pending:
                case NotificationStatus.Processing:
                case NotificationStatus.Scheduled:
                    stats.ByChannel[channel].Pending += count;
                    break;
            }
        }

        return stats;
    }

    /// <summary>
    /// Cria indexes otimizados pra queries dos workers
    /// </summary>
    private async Task CreateIndexesAsync()
    {
        var indexKeys = Builders<NotificationMessage>.IndexKeys;
        
        // Index composto pra buscar pending por canal e prioridade
        await _collection.Indexes.CreateOneAsync(new CreateIndexModel<NotificationMessage>(
            indexKeys.Ascending(x => x.Status).Ascending(x => x.Channel).Descending(x => x.Priority).Ascending(x => x.CreatedAt),
            new CreateIndexOptions { Name = "status_channel_priority_created" }
        ));

        // Index pra notificações agendadas
        await _collection.Indexes.CreateOneAsync(new CreateIndexModel<NotificationMessage>(
            indexKeys.Ascending(x => x.Status).Ascending(x => x.ScheduledAt),
            new CreateIndexOptions { Name = "status_scheduled" }
        ));

        // Index pra retry de falhadas
        await _collection.Indexes.CreateOneAsync(new CreateIndexModel<NotificationMessage>(
            indexKeys.Ascending(x => x.Status).Ascending(x => x.AttemptCount).Ascending(x => x.CreatedAt),
            new CreateIndexOptions { Name = "status_attempts_created" }
        ));
    }
}