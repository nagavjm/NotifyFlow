namespace NotifyFlow.Ticket.Application.DTOs;

public sealed record TicketDto(
    Guid Id,
    string Title,
    string Description,
    string Priority,
    string Status,
    string RequesterEmail,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);

public sealed record CreateTicketRequest(
    string Title,
    string Description,
    string Priority,
    string RequesterEmail);

public sealed record UpdateTicketRequest(
    string Title,
    string Description,
    string Priority,
    string Status);
