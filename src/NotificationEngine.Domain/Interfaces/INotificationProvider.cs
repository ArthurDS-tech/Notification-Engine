using NotificationEngine.Domain.Entities;

namespace NotificationEngine.Domain.Interfaces;

/// <summary>
/// Contrato base para todos os providers de notificação.
/// Cada canal (Email, SMS, etc) implementa esta interface.
/// </summary>
public interface INotificationProvider
{
    /// <summary>
    /// Canal que este provider suporta
    /// </summary>
    NotificationChannel Channel { get; }

    /// <summary>
    /// Envia uma notificação de forma assíncrona
    /// </summary>
    /// <param name="message">Mensagem a ser enviada</param>
    /// <param name="renderedContent">Conteúdo já renderizado do template</param>
    /// <param name="cancellationToken">Token de cancelamento</param>
    /// <returns>Resultado do envio</returns>
    Task<NotificationResult> SendAsync(
        NotificationMessage message, 
        RenderedContent renderedContent, 
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Verifica se o provider está saudável (health check)
    /// </summary>
    Task<bool> IsHealthyAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Resultado do envio de uma notificação
/// </summary>
public class NotificationResult
{
    public bool IsSuccess { get; set; }
    public string? ErrorMessage { get; set; }
    public string? ExternalId { get; set; } // ID do provider externo (SendGrid message ID, etc)
    public Dictionary<string, object> Metadata { get; set; } = new();

    public static NotificationResult Success(string? externalId = null, Dictionary<string, object>? metadata = null)
    {
        return new NotificationResult
        {
            IsSuccess = true,
            ExternalId = externalId,
            Metadata = metadata ?? new()
        };
    }

    public static NotificationResult Failure(string errorMessage, Dictionary<string, object>? metadata = null)
    {
        return new NotificationResult
        {
            IsSuccess = false,
            ErrorMessage = errorMessage,
            Metadata = metadata ?? new()
        };
    }
}

/// <summary>
/// Conteúdo renderizado de um template
/// </summary>
public class RenderedContent
{
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string? HtmlBody { get; set; }
    
    /// <summary>
    /// Metadata adicional específica do canal
    /// Ex: para Push pode ter "badge", "sound", etc
    /// </summary>
    public Dictionary<string, object> ChannelData { get; set; } = new();
}