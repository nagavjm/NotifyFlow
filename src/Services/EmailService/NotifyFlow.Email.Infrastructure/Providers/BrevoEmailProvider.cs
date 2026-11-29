using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NotifyFlow.Email.Application.Interfaces;

namespace NotifyFlow.Email.Infrastructure.Providers;

public sealed class BrevoEmailProvider : IEmailProvider
{
    private readonly HttpClient _httpClient;
    private readonly BrevoOptions _options;
    private readonly ILogger<BrevoEmailProvider> _logger;

    public string ProviderName => "Brevo";

    public BrevoEmailProvider(
        HttpClient httpClient,
        IOptions<BrevoOptions> options,
        ILogger<BrevoEmailProvider> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<EmailSendResult> SendAsync(EmailSendRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            return new EmailSendResult(
                ProviderOutcomeType.PermanentFailure,
                ProviderName,
                HttpStatusCode: 401,
                ErrorMessage: "Brevo API key is not configured.");
        }

        var payload = new BrevoRequest
        {
            Sender = new BrevoContact { Email = _options.SenderEmail, Name = _options.SenderName },
            To = [new BrevoContact { Email = request.RecipientEmail }],
            Subject = request.Subject,
            HtmlContent = request.HtmlBody,
            TextContent = request.TextBody,
            Tags = [request.EmailRequestId, request.SourceService, request.AttemptId]
        };

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "v3/smtp/email")
        {
            Content = JsonContent.Create(payload)
        };
        httpRequest.Headers.Add("api-key", _options.ApiKey);
        httpRequest.Headers.Add("X-Correlation-ID", request.CorrelationId);

        try
        {
            using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            var statusCode = (int)response.StatusCode;

            if (response.IsSuccessStatusCode)
            {
                var parsed = JsonSerializer.Deserialize<BrevoResponse>(body);
                return new EmailSendResult(
                    ProviderOutcomeType.Succeeded,
                    ProviderName,
                    ProviderMessageId: parsed?.MessageId,
                    HttpStatusCode: statusCode,
                    RawResponse: body);
            }

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                int? retryAfter = null;
                if (response.Headers.RetryAfter?.Delta is { } delta)
                {
                    retryAfter = (int)Math.Ceiling(delta.TotalSeconds);
                }

                return new EmailSendResult(
                    ProviderOutcomeType.RateLimited,
                    ProviderName,
                    HttpStatusCode: statusCode,
                    RetryAfterSeconds: retryAfter,
                    ErrorMessage: $"Brevo rate limit (429): {body}",
                    RawResponse: body);
            }

            if (statusCode >= 500)
            {
                return new EmailSendResult(
                    ProviderOutcomeType.TransientFailure,
                    ProviderName,
                    HttpStatusCode: statusCode,
                    ErrorMessage: $"Brevo transient error ({statusCode}): {body}",
                    RawResponse: body);
            }

            return new EmailSendResult(
                ProviderOutcomeType.PermanentFailure,
                ProviderName,
                HttpStatusCode: statusCode,
                ErrorMessage: $"Brevo permanent error ({statusCode}): {body}",
                RawResponse: body);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // HTTP client timeout after possible request transmission -> Ambiguous!
            _logger.LogWarning("Brevo HTTP timeout for EmailRequestId={EmailRequestId}, AttemptId={AttemptId}",
                request.EmailRequestId, request.AttemptId);
            return new EmailSendResult(
                ProviderOutcomeType.Ambiguous,
                ProviderName,
                ErrorMessage: "HTTP timeout after possible request transmission to Brevo.");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Brevo connection/network error for EmailRequestId={EmailRequestId}", request.EmailRequestId);
            return new EmailSendResult(
                ProviderOutcomeType.Ambiguous,
                ProviderName,
                ErrorMessage: $"Network error during Brevo request: {ex.Message}");
        }
    }
}
