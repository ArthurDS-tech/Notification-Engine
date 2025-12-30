using FluentValidation;
using NotificationEngine.Application.Commands;
using NotificationEngine.Domain.Entities;

namespace NotificationEngine.Application.Validators;

/// <summary>
/// Validador para o comando de envio de notificação.
/// Garante que os dados básicos estão corretos antes de processar.
/// </summary>
public class SendNotificationValidator : AbstractValidator<SendNotificationCommand>
{
    public SendNotificationValidator()
    {
        RuleFor(x => x.Recipient)
            .NotEmpty()
            .WithMessage("Recipient é obrigatório")
            .MaximumLength(500)
            .WithMessage("Recipient não pode ter mais de 500 caracteres");

        RuleFor(x => x.TemplateId)
            .NotEmpty()
            .WithMessage("TemplateId é obrigatório")
            .MaximumLength(100)
            .WithMessage("TemplateId não pode ter mais de 100 caracteres");

        RuleFor(x => x.Channel)
            .IsInEnum()
            .WithMessage("Canal inválido");

        RuleFor(x => x.Priority)
            .IsInEnum()
            .WithMessage("Prioridade inválida");

        // Validações específicas por canal
        RuleFor(x => x.Recipient)
            .EmailAddress()
            .When(x => x.Channel == NotificationChannel.Email)
            .WithMessage("Email inválido");

        RuleFor(x => x.Recipient)
            .Matches(@"^\+?[1-9]\d{1,14}$") // Formato internacional básico
            .When(x => x.Channel == NotificationChannel.SMS)
            .WithMessage("Número de telefone inválido (use formato internacional)");

        // ScheduledAt não pode ser no passado
        RuleFor(x => x.ScheduledAt)
            .GreaterThan(DateTimeOffset.UtcNow.AddMinutes(-1)) // 1 min de tolerância pra clock skew
            .When(x => x.ScheduledAt.HasValue)
            .WithMessage("Data de agendamento não pode ser no passado");

        // Não agendar muito longe no futuro (1 ano max)
        RuleFor(x => x.ScheduledAt)
            .LessThan(DateTimeOffset.UtcNow.AddYears(1))
            .When(x => x.ScheduledAt.HasValue)
            .WithMessage("Data de agendamento não pode ser mais de 1 ano no futuro");
    }
}