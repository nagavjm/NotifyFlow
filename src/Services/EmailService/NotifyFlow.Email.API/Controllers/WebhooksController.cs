using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using NotifyFlow.Email.Application.Interfaces;
using NotifyFlow.Email.Infrastructure.Providers;

namespace NotifyFlow.Email.API.Controllers;

[ApiController]
[Route("api/webhooks")]
public sealed class WebhooksController : ControllerBase
{
    private readonly IBrevoWebhookService _webhookService;
    private readonly BrevoOptions _brevoOptions;

    public WebhooksController(IBrevoWebhookService webhookService, IOptions<BrevoOptions> brevoOptions)
    {
        _webhookService = webhookService;
        _brevoOptions = brevoOptions.Value;
    }

    [HttpPost("brevo")]
    [AllowAnonymous]
    public async Task<IActionResult> ReceiveBrevo(
        [FromHeader(Name = "X-Brevo-Webhook-Secret")] string? webhookSecret,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(_brevoOptions.WebhookSecret) &&
            !string.Equals(webhookSecret, _brevoOptions.WebhookSecret, StringComparison.Ordinal))
        {
            return Unauthorized();
        }

        using var reader = new StreamReader(Request.Body);
        var rawJson = await reader.ReadToEndAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return BadRequest(new { message = "Empty webhook payload." });
        }

        var payload = JsonSerializer.Deserialize<BrevoWebhookPayload>(rawJson, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        if (payload is null || string.IsNullOrWhiteSpace(payload.Event))
        {
            return BadRequest(new { message = "Invalid Brevo webhook payload." });
        }

        await _webhookService.IngestAsync(rawJson, payload, cancellationToken);
        return Accepted();
    }
}
