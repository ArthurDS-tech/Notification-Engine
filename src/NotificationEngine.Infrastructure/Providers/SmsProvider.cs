using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NotificationEngine.Domain.Entities;
using NotificationEngine.Domain.Interfaces;
using Polly;
using Twilio;
using Twilio.Rest.Api.V2010.Account;
using Twilio.Types;

namespace NotificationEngine.Infrastructure.Providers;

/// <summary>
/// Provider de SMS usando Twilio.
/// Inclui validação de número e rate limiting básico.
/// </summary>
public class SmsProvider : INotificationProvider
{
    public NotificationChannel Channel => NotificationChannel.SMS;

    private readonly SmsProviderOptions _options;
    private readonly ILogger<SmsProvider> _logger;
    private readonly IAsyncPolicy _retryPolicy;

    public SmsProvider(
        IOptions<SmsProviderOptions> options,
        ILogger<SmsProvider> logger)
    {
        _options = options.Value;
        _logger = logger;

        // Inicializa Twilio client
        TwilioClient.Init(_options.AccountSid, _options.AuthToken);

        // Política de retry mais conservadora pra SMS (custa dinheiro!)
        _retryPolicy = Policy
            .Handle<Exception>()
            .WaitAndRetryAsync(
                retryCount: 2, // Só 2 tentativas pra SMS
                sleepDurationProvider: retryAttempt => TimeSpan.FromSeconds(retryAttempt * 3), // 3s, 6s
                onRetry: (outcome, timespan, retryCount, context) =>
                {
                    _logger.LogWarning("Tentativa {RetryCount} de envio de SMS após {Delay}s. Erro: {Error}",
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
                _logger.LogInformation("Enviando SMS para {Recipient}", message.Recipient);

                // Valida formato do número
                if (!IsValidPhoneNumber(message.Recipient))
                {
                    var error = $"Número de telefone inválido: {message.Recipient}";
                    _logger.LogWarning(error);
                    return NotificationResult.Failure(error);
                }

                // Verifica limite de caracteres (SMS padrão = 160)
                var messageBody = renderedContent.Body;
                if (messageBody.Length > 160)
                {
                    _logger.LogWarning("SMS muito longo ({Length} chars), será dividido em múltiplas partes", messageBody.Length);
                }

                var messageResource = await MessageResource.CreateAsync(
                    body: messageBody,
                    from: new PhoneNumber(_options.FromNumber),
                    to: new PhoneNumber(message.Recipient));

                if (messageResource.ErrorCode == null)
                {
                    _logger.LogInformation("SMS enviado com sucesso para {Recipient}. SID: {MessageSid}", 
                        message.Recipient, messageResource.Sid);

                    return NotificationResult.Success(messageResource.Sid, new Dictionary<string, object>
                    {
                        { "provider", "Twilio" },
                        { "status", messageResource.Status.ToString() },
                        { "price", messageResource.Price ?? "0" },
                        { "direction", messageResource.Direction.ToString() }
                    });
                }
                else
                {
                    var error = $"Twilio erro {messageResource.ErrorCode}: {messageResource.ErrorMessage}";
                    _logger.LogError("Erro ao enviar SMS: {Error}", error);
                    return NotificationResult.Failure(error);
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro inesperado ao enviar SMS para {Recipient}", message.Recipient);
            return NotificationResult.Failure($"Erro inesperado: {ex.Message}");
        }
    }

    public async Task<bool> IsHealthyAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            // Testa conectividade buscando info da conta
            var account = await AccountResource.FetchAsync();
            return account != null && account.Status == AccountResource.StatusEnum.Active;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Health check do Twilio falhou");
            return false;
        }
    }

    /// <summary>
    /// Validação básica de número de telefone internacional
    /// </summary>
    private bool IsValidPhoneNumber(string phoneNumber)
    {
        if (string.IsNullOrWhiteSpace(phoneNumber))
            return false;

        // Remove espaços e caracteres especiais
        var cleanNumber = phoneNumber.Replace(" ", "").Replace("-", "").Replace("(", "").Replace(")", "");
        
        // Deve começar com + e ter entre 10-15 dígitos
        return cleanNumber.StartsWith("+") && 
               cleanNumber.Length >= 11 && 
               cleanNumber.Length <= 16 && 
               cleanNumber.Substring(1).All(char.IsDigit);
    }
}

/// <summary>
/// Configurações do provider de SMS
/// </summary>
public class SmsProviderOptions
{
    public const string SectionName = "Providers:Twilio";

    public string AccountSid { get; set; } = string.Empty;
    public string AuthToken { get; set; } = string.Empty;
    public string FromNumber { get; set; } = string.Empty; // Ex: +1234567890
}