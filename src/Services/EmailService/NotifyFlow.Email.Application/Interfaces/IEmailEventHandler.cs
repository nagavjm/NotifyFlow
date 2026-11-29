using NotifyFlow.Messaging.Contracts.Events;

namespace NotifyFlow.Email.Application.Interfaces;

public enum MessageDisposition
{
    Complete = 0,
    Abandon = 1,
    DeadLetter = 2
}

public sealed record EmailHandlingResult(
    MessageDisposition Disposition,
    string? Reason = null,
    string? ErrorDescription = null);

public interface IEmailEventHandler
{
    Task<EmailHandlingResult> HandleAsync(
        EmailRequestedEvent @event,
        string messageId,
        int deliveryCount,
        CancellationToken cancellationToken = default);
}
