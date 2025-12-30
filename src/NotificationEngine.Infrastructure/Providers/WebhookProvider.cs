using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NotificationEngine.Domain.Entities;
using NotificationEngine.Domain.Interfaces;
using Polly;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace NotificationEngine.Infrastructure.Providers;

/// <summary>
/// Provider de Webhook para notificações HTTP.
/// Inclui assinatura HMAC pra segurança e retry robusto.
/// </summary>
public class WebhookProvider : INotificationProvider
{
    public NotificationChannel Channel => NotificationChannel.Webhook;

    private readonly HttpClient _httpClient;
    private readonly WebhookProviderOptions _options;
    private readonly ILogger<WebhookProvider> _logger;
    private readonly IAsyncPolicy _retryPolicy;

    public WebhookProvider(
        HttpClient httpClient,
        IOptions<WebhookProviderOptions> options,
        ILogger<WebhookProvider> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;

        // Configura timeout padrão
        _httpClient.Timeout = TimeSpan.FromSeconds(_options.TimeoutSeconds);

        // Política de retry mais agressiva pra webhooks
        _retryPolicy = Policy
            .Handle<HttpRequestException>()
            .Or<TaskCanceledException>()
            .WaitAndRetryAsync(
                retryCount: 5, // Webhooks podem ser instáveis
                sleepDurationProvider: retryAttempt => TimeSpan.FromSeconds(Math.Min(Math.Pow(2, retryAttempt), 30)), // Max 30s
                onRetry: (outcome, timespan, retryCount, context) =>
                {
                    _logger.LogWarning("Tentativa {RetryCount} de webhook após {Delay}s. Erro: {Error}",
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
                // O recipient pra webhook é a URL de destino
                var webhookUrl = message.Recipient;
                
                _logger.LogInformation("Enviando webhook para {WebhookUrl}", webhookUrl);

                // Valida URL
                if (!Uri.TryCreate(webhookUrl, UriKind.Absolute, out var uri) || 
                    (uri.Scheme != "http" && uri.Scheme != "https"))
                {
                    var error = $"URL de webhook inválida: {webhookUrl}";
                    _logger.LogWarning(error);
                    return NotificationResult.Failure(error);
                }

                // Monta payload do webhook
                var payload = new
                {
                    id = message.Id,
                    timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                    event = "notification",
                    data = new
                    {
                        template_id = message.TemplateId,
                        channel = message.Channel.ToString(),
                        priority = message.Priority.ToString(),
                        subject = renderedContent.Subject,
                        body = renderedContent.Body,
                        variables = message.Variables,
                        metadata = message.Metadata
                    }
                };

                var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions 
                { 
                    PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower 
                });

                var content = new StringContent(json, Encoding.UTF8, "application/json");

                // Adiciona headers de segurança
                content.Headers.Add("X-Notification-Id", message.Id.ToString());
                content.Headers.Add("X-Timestamp", DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString());
                
                // Adiciona assinatura HMAC se configurada
                if (!string.IsNullOrEmpty(_options.SecretKey))
                {
                    var signature = GenerateHmacSignature(json, _options.SecretKey);
                    content.Headers.Add("X-Signature", $"sha256={signature}");
                }

                var response = await _httpClient.PostAsync(webhookUrl, content, cancellationToken);

                if (response.IsSuccessStatusCode)
                {
                    var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
                    
                    _logger.LogInformation("Webhook enviado com sucesso para {WebhookUrl}. Status: {StatusCode}", 
                        webhookUrl, response.StatusCode);

                    return NotificationResult.Success(response.Headers.GetValues("X-Request-Id")?.FirstOrDefault(), 
                        new Dictionary<string, object>
                        {
                            { "provider", "Webhook" },
                            { "status_code", (int)response.StatusCode },
                            { "response_body", responseBody.Length > 1000 ? responseBody.Substring(0, 1000) + "..." : responseBody }
                        });
                }
                else
                {
                    var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
                    var error = $"Webhook retornou {response.StatusCode}: {errorBody}";
                    
                    _logger.LogError("Erro ao enviar webhook: {Error}", error);
                    return NotificationResult.Failure(error);
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro inesperado ao enviar webhook para {WebhookUrl}", message.Recipient);
            return NotificationResult.Failure($"Erro inesperado: {ex.Message}");
        }
    }

    public async Task<bool> IsHealthyAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            // Testa conectividade básica HTTP
            var response = await _httpClient.GetAsync("https://httpbin.org/status/200", cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Health check do Webhook falhou");
            return false;
        }
    }

    /// <summary>
    /// Gera assinatura HMAC-SHA256 pra validação de segurança
    /// </summary>
    private string GenerateHmacSignature(string payload, string secret)
    {
        var keyBytes = Encoding.UTF8.GetBytes(secret);
        var payloadBytes = Encoding.UTF8.GetBytes(payload);
        
        using var hmac = new HMACSHA256(keyBytes);
        var hashBytes = hmac.ComputeHash(payloadBytes);
        
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }
}

/// <summary>
/// Configurações do provider de webhook
/// </summary>
public class WebhookProviderOptions
{
    public const string SectionName = "Providers:Webhook";

    public string SecretKey { get; set; } = string.Empty; // Pra assinatura HMAC
    public int TimeoutSeconds { get; set; } = 30;
    public string UserAgent { get; set; } = "NotificationEngine/1.0";
}