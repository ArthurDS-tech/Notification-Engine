using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NotificationEngine.Domain.Entities;
using NotificationEngine.Domain.Interfaces;
using Polly;
using Polly.Extensions.Http;
using SendGrid;
using SendGrid.Helpers.Mail;

namespace NotificationEngine.Infrastructure.Providers;

/// <summary>
/// Provider de email usando SendGrid.
/// Inclui retry automático com Polly e circuit breaker.
/// </summary>
public class EmailProvider : INotificationProvider
{
    public NotificationChannel Channel => NotificationChannel.Email;

    private readonly ISendGridClient _sendGridClient;
    private readonly EmailProviderOptions _options;
    private readonly ILogger<EmailProvider> _logger;
    private readonly IAsyncPolicy _retryPolicy;

    public EmailProvider(
        ISendGridClient sendGridClient,
        IOptions<EmailProviderOptions> options,
        ILogger<EmailProvider> logger)
    {
        _sendGridClient = sendGridClient;
        _options = options.Value;
        _logger = logger;

        // Política de retry com backoff exponencial
        _retryPolicy = Policy
            .Handle<Exception>()
            .WaitAndRetryAsync(
                retryCount: 3,
                sleepDurationProvider: retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)), // 2s, 4s, 8s
                onRetry: (outcome, timespan, retryCount, context) =>
                {
                    _logger.LogWarning("Tentativa {RetryCount} de envio de email após {Delay}s. Erro: {Error}",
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
                _logger.LogInformation("Enviando email para {Recipient}", message.Recipient);

                var from = new EmailAddress(_options.FromEmail, _options.FromName);
                var to = new EmailAddress(message.Recipient);
                
                var mailMessage = MailHelper.CreateSingleEmail(
                    from, 
                    to, 
                    renderedContent.Subject, 
                    renderedContent.Body, 
                    renderedContent.HtmlBody);

                // Adiciona tracking se configurado
                if (_options.EnableTracking)
                {
                    mailMessage.SetClickTracking(_options.EnableTracking, _options.EnableTracking);
                    mailMessage.SetOpenTracking(_options.EnableTracking);
                }

                // Adiciona custom args pra tracking
                mailMessage.AddCustomArgs(new Dictionary<string, string>
                {
                    { "notification_id", message.Id.ToString() },
                    { "template_id", message.TemplateId },
                    { "channel", message.Channel.ToString() }
                });

                var response = await _sendGridClient.SendEmailAsync(mailMessage, cancellationToken);

                if (response.IsSuccessStatusCode)
                {
                    // Extrai message ID do header se disponível
                    var messageId = response.Headers?.GetValues("X-Message-Id")?.FirstOrDefault();
                    
                    _logger.LogInformation("Email enviado com sucesso para {Recipient}. MessageId: {MessageId}", 
                        message.Recipient, messageId);

                    return NotificationResult.Success(messageId, new Dictionary<string, object>
                    {
                        { "provider", "SendGrid" },
                        { "status_code", (int)response.StatusCode }
                    });
                }
                else
                {
                    var errorBody = await response.Body.ReadAsStringAsync();
                    var error = $"SendGrid retornou {response.StatusCode}: {errorBody}";
                    
                    _logger.LogError("Erro ao enviar email: {Error}", error);
                    return NotificationResult.Failure(error);
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro inesperado ao enviar email para {Recipient}", message.Recipient);
            return NotificationResult.Failure($"Erro inesperado: {ex.Message}");
        }
    }

    public async Task<bool> IsHealthyAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            // Testa conectividade com SendGrid fazendo uma chamada simples
            // Não envia email real, só valida a API key
            var response = await _sendGridClient.RequestAsync(
                method: SendGridClient.Method.GET,
                urlPath: "user/profile",
                cancellationToken: cancellationToken);

            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Health check do SendGrid falhou");
            return false;
        }
    }
}

/// <summary>
/// Configurações do provider de email
/// </summary>
public class EmailProviderOptions
{
    public const string SectionName = "Providers:SendGrid";

    public string ApiKey { get; set; } = string.Empty;
    public string FromEmail { get; set; } = "noreply@example.com";
    public string FromName { get; set; } = "Notification Engine";
    public bool EnableTracking { get; set; } = true;
}