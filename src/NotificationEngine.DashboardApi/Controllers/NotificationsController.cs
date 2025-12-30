using MediatR;
using Microsoft.AspNetCore.Mvc;
using NotificationEngine.Application.Commands;
using NotificationEngine.Domain.Interfaces;

namespace NotificationEngine.DashboardApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class NotificationsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly INotificationRepository _notificationRepository;

    public NotificationsController(IMediator mediator, INotificationRepository notificationRepository)
    {
        _mediator = mediator;
        _notificationRepository = notificationRepository;
    }

    /// <summary>
    /// Envia uma nova notificação
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> SendNotification([FromBody] SendNotificationCommand command)
    {
        var result = await _mediator.Send(command);
        
        if (result.IsSuccess)
        {
            return Ok(new { notificationId = result.NotificationId, message = "Notificação enviada com sucesso!" });
        }
        
        return BadRequest(new { error = result.ErrorMessage });
    }

    /// <summary>
    /// Busca uma notificação por ID
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetNotification(Guid id)
    {
        var notification = await _notificationRepository.GetByIdAsync(id);
        
        if (notification == null)
        {
            return NotFound(new { error = "Notificação não encontrada" });
        }
        
        return Ok(notification);
    }

    /// <summary>
    /// Lista notificações pendentes
    /// </summary>
    [HttpGet("pending")]
    public async Task<IActionResult> GetPendingNotifications(
        [FromQuery] string? channel = null,
        [FromQuery] int limit = 50)
    {
        Domain.Entities.NotificationChannel? channelEnum = null;
        
        if (!string.IsNullOrEmpty(channel) && Enum.TryParse<Domain.Entities.NotificationChannel>(channel, true, out var parsed))
        {
            channelEnum = parsed;
        }
        
        var notifications = await _notificationRepository.GetPendingAsync(channelEnum, limit);
        
        return Ok(new 
        { 
            count = notifications.Count,
            notifications = notifications.Select(n => new 
            {
                id = n.Id,
                channel = n.Channel.ToString(),
                recipient = n.Recipient,
                templateId = n.TemplateId,
                priority = n.Priority.ToString(),
                status = n.Status.ToString(),
                createdAt = n.CreatedAt,
                attemptCount = n.AttemptCount,
                lastError = n.LastError
            })
        });
    }

    /// <summary>
    /// Obtém estatísticas de notificações
    /// </summary>
    [HttpGet("stats")]
    public async Task<IActionResult> GetStats(
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null)
    {
        var stats = await _notificationRepository.GetStatsAsync(from, to);
        
        return Ok(new 
        {
            period = new 
            {
                from = from?.ToString("yyyy-MM-dd HH:mm:ss"),
                to = to?.ToString("yyyy-MM-dd HH:mm:ss")
            },
            totals = new 
            {
                pending = stats.TotalPending,
                processing = stats.TotalProcessing,
                delivered = stats.TotalDelivered,
                failed = stats.TotalFailed,
                scheduled = stats.TotalScheduled
            },
            byChannel = stats.ByChannel.ToDictionary(
                kvp => kvp.Key.ToString().ToLower(),
                kvp => new 
                {
                    delivered = kvp.Value.Delivered,
                    failed = kvp.Value.Failed,
                    pending = kvp.Value.Pending
                }
            )
        });
    }
}