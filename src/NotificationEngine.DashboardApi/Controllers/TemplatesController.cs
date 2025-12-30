using Microsoft.AspNetCore.Mvc;
using NotificationEngine.Domain.Entities;
using NotificationEngine.Domain.Interfaces;

namespace NotificationEngine.DashboardApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TemplatesController : ControllerBase
{
    private readonly ITemplateRepository _templateRepository;

    public TemplatesController(ITemplateRepository templateRepository)
    {
        _templateRepository = templateRepository;
    }

    /// <summary>
    /// Lista todos os templates
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetTemplates([FromQuery] string? channel = null)
    {
        NotificationChannel? channelEnum = null;
        
        if (!string.IsNullOrEmpty(channel) && Enum.TryParse<NotificationChannel>(channel, true, out var parsed))
        {
            channelEnum = parsed;
        }
        
        var templates = await _templateRepository.GetAllAsync(channelEnum);
        
        return Ok(new 
        { 
            count = templates.Count,
            templates = templates.Select(t => new 
            {
                id = t.Id,
                name = t.Name,
                channel = t.Channel.ToString(),
                subject = t.Subject,
                body = t.Body,
                htmlBody = t.HtmlBody,
                requiredVariables = t.RequiredVariables,
                channelConfig = t.ChannelConfig,
                isActive = t.IsActive,
                createdAt = t.CreatedAt,
                createdBy = t.CreatedBy
            })
        });
    }

    /// <summary>
    /// Busca um template por ID
    /// </summary>
    [HttpGet("{id}")]
    public async Task<IActionResult> GetTemplate(string id)
    {
        var template = await _templateRepository.GetByIdAsync(id);
        
        if (template == null)
        {
            return NotFound(new { error = "Template não encontrado" });
        }
        
        return Ok(template);
    }

    /// <summary>
    /// Cria um novo template
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateTemplate([FromBody] CreateTemplateRequest request)
    {
        var template = new NotificationTemplate
        {
            Id = request.Id,
            Name = request.Name,
            Channel = request.Channel,
            Subject = request.Subject,
            Body = request.Body,
            HtmlBody = request.HtmlBody,
            RequiredVariables = request.RequiredVariables ?? new List<string>(),
            ChannelConfig = request.ChannelConfig ?? new Dictionary<string, object>(),
            CreatedBy = "dashboard-api"
        };

        // Valida se já existe
        if (await _templateRepository.ExistsAsync(template.Id))
        {
            return Conflict(new { error = "Template com este ID já existe" });
        }

        await _templateRepository.SaveAsync(template);
        
        return CreatedAtAction(nameof(GetTemplate), new { id = template.Id }, template);
    }

    /// <summary>
    /// Atualiza um template existente
    /// </summary>
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateTemplate(string id, [FromBody] UpdateTemplateRequest request)
    {
        var existingTemplate = await _templateRepository.GetByIdAsync(id);
        
        if (existingTemplate == null)
        {
            return NotFound(new { error = "Template não encontrado" });
        }

        // Atualiza campos
        existingTemplate.Name = request.Name ?? existingTemplate.Name;
        existingTemplate.Subject = request.Subject ?? existingTemplate.Subject;
        existingTemplate.Body = request.Body ?? existingTemplate.Body;
        existingTemplate.HtmlBody = request.HtmlBody ?? existingTemplate.HtmlBody;
        existingTemplate.RequiredVariables = request.RequiredVariables ?? existingTemplate.RequiredVariables;
        existingTemplate.ChannelConfig = request.ChannelConfig ?? existingTemplate.ChannelConfig;
        existingTemplate.IsActive = request.IsActive ?? existingTemplate.IsActive;

        await _templateRepository.SaveAsync(existingTemplate);
        
        return Ok(existingTemplate);
    }

    /// <summary>
    /// Remove um template
    /// </summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteTemplate(string id)
    {
        var template = await _templateRepository.GetByIdAsync(id);
        
        if (template == null)
        {
            return NotFound(new { error = "Template não encontrado" });
        }

        await _templateRepository.DeleteAsync(id);
        
        return NoContent();
    }
}

public class CreateTemplateRequest
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public NotificationChannel Channel { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string? HtmlBody { get; set; }
    public List<string>? RequiredVariables { get; set; }
    public Dictionary<string, object>? ChannelConfig { get; set; }
}

public class UpdateTemplateRequest
{
    public string? Name { get; set; }
    public string? Subject { get; set; }
    public string? Body { get; set; }
    public string? HtmlBody { get; set; }
    public List<string>? RequiredVariables { get; set; }
    public Dictionary<string, object>? ChannelConfig { get; set; }
    public bool? IsActive { get; set; }
}