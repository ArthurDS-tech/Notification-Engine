using NotificationEngine.Domain.Entities;

namespace NotificationEngine.Domain.Interfaces;

/// <summary>
/// Engine para renderização de templates com variáveis dinâmicas
/// </summary>
public interface ITemplateEngine
{
    /// <summary>
    /// Renderiza um template com as variáveis fornecidas
    /// </summary>
    /// <param name="template">Template a ser renderizado</param>
    /// <param name="variables">Variáveis para substituição</param>
    /// <param name="cancellationToken">Token de cancelamento</param>
    /// <returns>Conteúdo renderizado</returns>
    Task<RenderedContent> RenderAsync(
        NotificationTemplate template, 
        Dictionary<string, object> variables, 
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Renderiza apenas uma string template (útil pra testes)
    /// </summary>
    /// <param name="templateString">String do template</param>
    /// <param name="variables">Variáveis para substituição</param>
    /// <returns>String renderizada</returns>
    Task<string> RenderStringAsync(string templateString, Dictionary<string, object> variables);

    /// <summary>
    /// Valida se um template é válido (sintaxe Liquid)
    /// </summary>
    /// <param name="templateString">Template a ser validado</param>
    /// <returns>True se válido, false caso contrário</returns>
    bool ValidateTemplate(string templateString);
}