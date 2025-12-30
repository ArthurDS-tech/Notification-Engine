using Liquid.NET;
using Liquid.NET.Constants;
using Microsoft.Extensions.Logging;
using NotificationEngine.Domain.Entities;
using NotificationEngine.Domain.Interfaces;

namespace NotificationEngine.Infrastructure.Services;

/// <summary>
/// Template engine usando Liquid.NET pra renderização dinâmica.
/// Mais leve que Razor e perfeito pra templates editáveis pelos admins.
/// </summary>
public class LiquidTemplateEngine : ITemplateEngine
{
    private readonly ILogger<LiquidTemplateEngine> _logger;
    private readonly LiquidTemplate _liquidTemplate;

    public LiquidTemplateEngine(ILogger<LiquidTemplateEngine> logger)
    {
        _logger = logger;
        _liquidTemplate = LiquidTemplate.Create("");
    }

    public async Task<RenderedContent> RenderAsync(
        NotificationTemplate template, 
        Dictionary<string, object> variables, 
        CancellationToken cancellationToken = default)
    {
        try
        {
            // Converte variáveis pra formato Liquid
            var liquidVariables = ConvertToLiquidVariables(variables);

            // Renderiza subject
            var renderedSubject = await RenderStringAsync(template.Subject, variables);

            // Renderiza body
            var renderedBody = await RenderStringAsync(template.Body, variables);

            // Renderiza HTML body se existir
            string? renderedHtmlBody = null;
            if (!string.IsNullOrEmpty(template.HtmlBody))
            {
                renderedHtmlBody = await RenderStringAsync(template.HtmlBody, variables);
            }

            return new RenderedContent
            {
                Subject = renderedSubject,
                Body = renderedBody,
                HtmlBody = renderedHtmlBody,
                ChannelData = template.ChannelConfig
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao renderizar template {TemplateId}", template.Id);
            
            // Se o template não renderizar, loga o erro mas não trava o worker
            // Melhor uma notificação quebrada que zero notificação
            return new RenderedContent
            {
                Subject = $"[ERRO TEMPLATE] {template.Subject}",
                Body = $"[ERRO TEMPLATE] {template.Body}\n\nErro: {ex.Message}",
                HtmlBody = template.HtmlBody
            };
        }
    }

    public async Task<string> RenderStringAsync(string templateString, Dictionary<string, object> variables)
    {
        try
        {
            if (string.IsNullOrEmpty(templateString))
                return string.Empty;

            var liquidTemplate = LiquidTemplate.Create(templateString);
            var liquidVariables = ConvertToLiquidVariables(variables);
            
            var result = await Task.Run(() => liquidTemplate.LiquidTemplate.Render(liquidVariables));
            
            return result.Result;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Erro ao renderizar string template: {Template}", templateString);
            return templateString; // Retorna o template original se falhar
        }
    }

    public bool ValidateTemplate(string templateString)
    {
        try
        {
            if (string.IsNullOrEmpty(templateString))
                return true;

            var template = LiquidTemplate.Create(templateString);
            return !template.HasParsingErrors;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Converte Dictionary C# pra formato que o Liquid entende
    /// </summary>
    private TemplateContext ConvertToLiquidVariables(Dictionary<string, object> variables)
    {
        var context = new TemplateContext();
        
        foreach (var kvp in variables)
        {
            var liquidValue = ConvertToLiquidValue(kvp.Value);
            context.DefineLocalVariable(kvp.Key, liquidValue);
        }
        
        return context;
    }

    /// <summary>
    /// Converte valores C# pra tipos Liquid
    /// </summary>
    private ILiquidValue ConvertToLiquidValue(object value)
    {
        return value switch
        {
            null => LiquidValue.CreateNilValue(),
            string s => LiquidValue.CreateStringValue(s),
            int i => LiquidValue.CreateNumberValue(i),
            long l => LiquidValue.CreateNumberValue(l),
            decimal d => LiquidValue.CreateNumberValue(d),
            double d => LiquidValue.CreateNumberValue((decimal)d),
            float f => LiquidValue.CreateNumberValue((decimal)f),
            bool b => LiquidValue.CreateBooleanValue(b),
            DateTime dt => LiquidValue.CreateDateValue(dt),
            DateTimeOffset dto => LiquidValue.CreateDateValue(dto.DateTime),
            Dictionary<string, object> dict => ConvertDictionaryToLiquid(dict),
            IEnumerable<object> list => ConvertListToLiquid(list),
            _ => LiquidValue.CreateStringValue(value.ToString() ?? "")
        };
    }

    private ILiquidValue ConvertDictionaryToLiquid(Dictionary<string, object> dict)
    {
        var liquidDict = new Dictionary<string, ILiquidValue>();
        foreach (var kvp in dict)
        {
            liquidDict[kvp.Key] = ConvertToLiquidValue(kvp.Value);
        }
        return LiquidValue.CreateDictionaryValue(liquidDict);
    }

    private ILiquidValue ConvertListToLiquid(IEnumerable<object> list)
    {
        var liquidList = list.Select(ConvertToLiquidValue).ToList();
        return LiquidValue.CreateArrayValue(liquidList);
    }
}