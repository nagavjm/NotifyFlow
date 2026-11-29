namespace NotifyFlow.Email.Application.Interfaces;

public sealed record BrevoWebhookPayload(
    string Event,
    string? Email,
    string? MessageId,
    long? TsEpoch,
    string? Date,
    List<string>? Tags,
    string? Reason);

public interface IBrevoWebhookService
{
    Task<bool> IngestAsync(string rawJson, BrevoWebhookPayload payload, CancellationToken cancellationToken = default);
    Task<int> ProcessPendingEventsAsync(int batchSize = 50, CancellationToken cancellationToken = default);
}
