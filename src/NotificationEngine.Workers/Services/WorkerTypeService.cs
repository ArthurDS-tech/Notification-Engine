namespace NotificationEngine.Workers.Services;

/// <summary>
/// Serviço pra determinar qual tipo de worker deve rodar.
/// Permite escalar workers independentemente por canal.
/// </summary>
public class WorkerTypeService
{
    private readonly string _workerType;
    private readonly HashSet<string> _enabledChannels;

    public WorkerTypeService(string workerType)
    {
        _workerType = workerType;
        _enabledChannels = ParseWorkerType(workerType);
    }

    public string WorkerType => _workerType;

    /// <summary>
    /// Verifica se este worker deve processar um canal específico
    /// </summary>
    public bool ShouldRunConsumer(string channel)
    {
        return _enabledChannels.Contains("All") || _enabledChannels.Contains(channel);
    }

    /// <summary>
    /// Lista os canais habilitados neste worker
    /// </summary>
    public IEnumerable<string> EnabledChannels => _enabledChannels;

    /// <summary>
    /// Parseia o tipo de worker da env var
    /// Exemplos: "All", "Email", "SMS,Push", "Email,Webhook"
    /// </summary>
    private HashSet<string> ParseWorkerType(string workerType)
    {
        if (string.IsNullOrWhiteSpace(workerType) || workerType.Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            return new HashSet<string> { "All" };
        }

        return workerType
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.Trim())
            .Where(t => IsValidChannel(t))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Valida se o canal é suportado
    /// </summary>
    private bool IsValidChannel(string channel)
    {
        var validChannels = new[] { "Email", "SMS", "Push", "Webhook" };
        return validChannels.Contains(channel, StringComparer.OrdinalIgnoreCase);
    }
}