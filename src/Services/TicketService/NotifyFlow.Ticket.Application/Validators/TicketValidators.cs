using FluentValidation;
using NotifyFlow.Ticket.Application.DTOs;

namespace NotifyFlow.Ticket.Application.Validators;

public sealed class CreateTicketRequestValidator : AbstractValidator<CreateTicketRequest>
{
    private static readonly string[] AllowedPriorities = ["Low", "Medium", "High", "Critical"];

    public CreateTicketRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Priority).NotEmpty().Must(p => AllowedPriorities.Contains(p, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Priority must be Low, Medium, High, or Critical.");
        RuleFor(x => x.RequesterEmail).NotEmpty().EmailAddress().MaximumLength(320);
    }
}

public sealed class UpdateTicketRequestValidator : AbstractValidator<UpdateTicketRequest>
{
    private static readonly string[] AllowedPriorities = ["Low", "Medium", "High", "Critical"];
    private static readonly string[] AllowedStatuses = ["Open", "InProgress", "Resolved", "Closed"];

    public UpdateTicketRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Priority).NotEmpty().Must(p => AllowedPriorities.Contains(p, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Priority must be Low, Medium, High, or Critical.");
        RuleFor(x => x.Status).NotEmpty().Must(s => AllowedStatuses.Contains(s, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Status must be Open, InProgress, Resolved, or Closed.");
    }
}
