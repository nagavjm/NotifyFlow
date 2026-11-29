namespace NotifyFlow.Email.Infrastructure.Providers;

public sealed class BrevoOptions
{
    public const string SectionName = "Brevo";

    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://api.brevo.com/";
    public string SenderEmail { get; set; } = "noreply@notifyflow.local";
    public string SenderName { get; set; } = "NotifyFlow";
    public bool UseMockProvider { get; set; } = true;
    public int TimeoutSeconds { get; set; } = 15;
    public string WebhookSecret { get; set; } = string.Empty;
}
