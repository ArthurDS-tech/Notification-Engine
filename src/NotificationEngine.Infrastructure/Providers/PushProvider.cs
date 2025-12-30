using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NotificationEngine.Domain.Entities;
using NotificationEngine.Domain.Interfaces;
using Polly;
using System.Text;
using System.Text.Json;

namespace NotificationEngine.Infrastructure.Providers;

/// <summary>
/// Provider de Push Notifications.
/// Mock implementation - em produção usaria Firebase Admin SDK ou Azure Notification Hubs.
/// </summary>
public class PushProvider : INotificationProvider
{
    public NotificationChannel Channel => NotificationChannel.Push;

    private readonly HttpClient _httpClient;
    private readonly PushProviderOptions _options;
    private readonly ILogger<PushProvider> _logger;
    private readonly IAsyncPolicy _retryPolicy;

    public PushProvider(
        HttpClient httpClient,
        IOptions<PushProviderOptions> options,
        ILogger<PushProvider> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;

        // Configura headers padrão pra Firebase
        if (!string.IsNullOrEmpty(_options.ServerKey))
        {
            _httpClient.DefaultRequestHeaders.Add("Authorization", $"key={_options.ServerKey}");
        }

        _retryPolicy = Policy
            .Handle<HttpRequestException>()
            .Or<TaskCanceledException>()
            .WaitAndRetryAsync(
                retryCount: 3,
                sleepDurationProvider: retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)),
                onRetry: (outcome, timespan, retryCount, context) =>
                {
                    _logger.LogWarning("Tentativa {RetryCount} de envio de push após {Delay}s. Erro: {Error}",
                        retryCount, timespan.TotalSeconds, outcome.Exception?.Message);
                });
    }

    public async Task<NotificationResult> SendAsync(
        NotificationMessage message, 
        RenderedContent renderedContent, 
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await _retryPolicy.ExecuteAsync(async () =>
            {
                _logger.LogInformation("Enviando push notification para {Recipient}", message.Recipient);

                // Em ambiente de desenvolvimento, simula o envio
                if (_options.MockMode)
                {
                    return await SimulatePushSend(message, renderedContent);
                }

                // Monta payload Firebase FCM
                var payload = new
                {
                    to = message.Recipient, // Device token
                    notification = new
                    {
                        title = renderedContent.Subject,
                        body = renderedContent.Body,
                        icon = renderedContent.ChannelData.GetValueOrDefault("icon", "default"),
                        sound = renderedContent.ChannelData.GetValueOrDefault("sound", "default"),
                        badge = renderedContent.ChannelData.GetValueOrDefault("badge", 1)
                    },
                    data = new Dictionary<string, object>
                    {
                        { "notification_id", message.Id.ToString() },
                        { "template_id", message.TemplateId },
                        { "custom_data", JsonSerializer.Serialize(message.Variables) }
                    }
                };

                var json = JsonSerializer.Serialize(payload);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var response = await _httpClient.PostAsync(
                    "https://fcm.googleapis.com/fcm/send", 
                    content, 
                    cancellationToken);

                if (response.IsSuccessStatusCode)
                {
                    var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
                    var fcmResponse = JsonSerializer.Deserialize<FcmResponse>(responseBody);

                    if (fcmResponse?.Success == 1)
                    {
                        _logger.LogInformation("Push notification enviado com sucesso para {Recipient}. MessageId: {MessageId}", 
                            message.Recipient, fcmResponse.Results?.FirstOrDefault()?.MessageId);

                        return NotificationResult.Success(fcmResponse.Results?.FirstOrDefault()?.MessageId, new Dictionary<string, object>
                        {
                            { "provider", "Firebase" },
                            { "multicast_id", fcmResponse.MulticastId ?? 0 }
                        });
                    }
                    else
                    {
                        var error = fcmResponse?.Results?.FirstOrDefault()?.Error ?? "Erro desconhecido do FCM";
                        _logger.LogError("Erro FCM ao enviar push: {Error}", error);
                        return NotificationResult.Failure(error);
                    }
                }
                else
                {
                    var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
                    var error = $"FCM retornou {response.StatusCode}: {errorBody}";
                    _logger.LogError("Erro HTTP ao enviar push: {Error}", error);
                    return NotificationResult.Failure(error);
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro inesperado ao enviar push para {Recipient}", message.Recipient);
            return NotificationResult.Failure($"Erro inesperado: {ex.Message}");
        }
    }

    public async Task<bool> IsHealthyAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            if (_options.MockMode)
                return true;

            // Testa conectividade com FCM
            var response = await _httpClient.GetAsync("https://fcm.googleapis.com/", cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Health check do Firebase falhou");
            return false;
        }
    }

    /// <summary>
    /// Simula envio de push em modo desenvolvimento
    /// </summary>
    private async Task<NotificationResult> SimulatePushSend(NotificationMessage message, RenderedContent renderedContent)
    {
        // Simula delay de rede
        await Task.Delay(Random.Shared.Next(100, 500));

        // Simula falha ocasional (5% das vezes)
        if (Random.Shared.Next(1, 21) == 1)
        {
            _logger.LogWarning("Simulando falha de push notification");
            return NotificationResult.Failure("Simulated network error");
        }

        var mockMessageId = $"mock_{Guid.NewGuid():N}";
        _logger.LogInformation("🔔 MOCK Push enviado para {Recipient}: {Title} - {Body}", 
            message.Recipient, renderedContent.Subject, renderedContent.Body);

        return NotificationResult.Success(mockMessageId, new Dictionary<string, object>
        {
            { "provider", "Mock Firebase" },
            { "mock", true }
        });
    }
}

/// <summary>
/// Configurações do provider de push
/// </summary>
public class PushProviderOptions
{
    public const string SectionName = "Providers:Firebase";

    public string ProjectId { get; set; } = string.Empty;
    public string ServerKey { get; set; } = string.Empty;
    public bool MockMode { get; set; } = true; // Default true pra desenvolvimento
}

/// <summary>
/// Response do Firebase FCM
/// </summary>
public class FcmResponse
{
    public long? MulticastId { get; set; }
    public int Success { get; set; }
    public int Failure { get; set; }
    public List<FcmResult>? Results { get; set; }
}

public class FcmResult
{
    public string? MessageId { get; set; }
    public string? Error { get; set; }
}