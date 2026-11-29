namespace NotifyFlow.Email.Application.Interfaces;

public sealed record DeadLetterMessageDto(
    long SequenceNumber,
    string MessageId,
    string? CorrelationId,
    string? DeadLetterReason,
    string? DeadLetterErrorDescription,
    int DeliveryCount,
    DateTimeOffset EnqueuedTimeUtc,
    string Body);

public interface IServiceBusDlqService
{
    Task<IReadOnlyList<DeadLetterMessageDto>> PeekDeadLettersAsync(int maxMessages = 50, CancellationToken cancellationToken = default);
    Task<bool> ReplayAsync(long sequenceNumber, string actor, CancellationToken cancellationToken = default);
}
