using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace NotificationEngine.Domain.Entities;

/// <summary>
/// Template de notificação armazenado no MongoDB.
/// Permite edição fácil pelos admins sem deploy.
/// </summary>
public class NotificationTemplate
{
    [BsonId]
    [BsonRepresentation(BsonType.String)]
    public string Id { get; set; } = string.Empty; // Ex: "welcome-email", "order-confirmation-sms"

    /// <summary>
    /// Nome amigável do template
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Canal pra qual este template é válido
    /// </summary>
    public NotificationChannel Channel { get; set; }

    /// <summary>
    /// Assunto da mensagem (usado em emails principalmente)
    /// Suporta variáveis: "Bem-vindo, {{ userName }}!"
    /// </summary>
    public string Subject { get; set; } = string.Empty;

    /// <summary>
    /// Corpo da mensagem com sintaxe Liquid
    /// Ex: "Olá {{ userName }}, seu pedido {{ orderId }} foi confirmado!"
    /// </summary>
    public string Body { get; set; } = string.Empty;

    /// <summary>
    /// Template HTML (pra emails)
    /// </summary>
    public string? HtmlBody { get; set; }

    /// <summary>
    /// Se o template está ativo (permite desabilitar sem deletar)
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Variáveis esperadas pelo template (pra validação)
    /// </summary>
    public List<string> RequiredVariables { get; set; } = new();

    /// <summary>
    /// Configurações específicas do canal
    /// Ex: para SMS pode ter "maxLength": 160
    /// </summary>
    public Dictionary<string, object> ChannelConfig { get; set; } = new();

    /// <summary>
    /// Quando foi criado
    /// </summary>
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Última modificação
    /// </summary>
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Quem criou/editou por último
    /// </summary>
    public string CreatedBy { get; set; } = "system";

    /// <summary>
    /// Valida se todas as variáveis obrigatórias estão presentes
    /// </summary>
    public bool ValidateVariables(Dictionary<string, object> variables)
    {
        return RequiredVariables.All(required => variables.ContainsKey(required));
    }
}