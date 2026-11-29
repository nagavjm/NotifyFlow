using Microsoft.Extensions.Logging;
using NotifyFlow.Email.Application.Interfaces;

namespace NotifyFlow.Email.Infrastructure.Providers;

public sealed class MockEmailProvider : IEmailProvider
{
    private readonly ILogger<MockEmailProvider> _logger;

    public string ProviderName => "Mock";

    public MockEmailProvider(ILogger<MockEmailProvider> logger)
    {
        _logger = logger;
    }

    public Task<EmailSendResult> SendAsync(EmailSendRequest request, CancellationToken cancellationToken = default)
    {
        var mockMessageId = $"<mock-{Guid.NewGuid():N}@notifyflow.local>";
        _logger.LogInformation(
            "MockEmailProvider simulated send: To={Recipient}, Subject={Subject}, EmailRequestId={EmailRequestId}, MessageId={MessageId}",
            request.RecipientEmail, request.Subject, request.EmailRequestId, mockMessageId);

        return Task.FromResult(new EmailSendResult(
            ProviderOutcomeType.Succeeded,
            ProviderName,
            ProviderMessageId: mockMessageId,
            HttpStatusCode: 201,
            RawResponse: $"{{\"messageId\":\"{mockMessageId}\"}}"));
    }
}
