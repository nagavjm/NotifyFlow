namespace NotifyFlow.Email.Application.Interfaces;

public enum ProviderOutcomeType
{
    Succeeded = 0,
    TransientFailure = 1,
    PermanentFailure = 2,
    Ambiguous = 3,
    RateLimited = 4
}

public sealed record EmailSendRequest(
    string EmailRequestId,
    string AttemptId,
    string RecipientEmail,
    string Subject,
    string HtmlBody,
    string? TextBody,
    string SourceService,
    string CorrelationId);

public sealed record EmailSendResult(
    ProviderOutcomeType Outcome,
    string ProviderName,
    string? ProviderMessageId = null,
    int? HttpStatusCode = null,
    int? RetryAfterSeconds = null,
    string? ErrorMessage = null,
    string? RawResponse = null);

public interface IEmailProvider
{
    string ProviderName { get; }
    Task<EmailSendResult> SendAsync(EmailSendRequest request, CancellationToken cancellationToken = default);
}
