using System.Text.Json.Serialization;

namespace NotifyFlow.Email.Infrastructure.Providers;

public sealed class BrevoRequest
{
    [JsonPropertyName("sender")]
    public BrevoContact Sender { get; set; } = new();

    [JsonPropertyName("to")]
    public List<BrevoContact> To { get; set; } = [];

    [JsonPropertyName("subject")]
    public string Subject { get; set; } = string.Empty;

    [JsonPropertyName("htmlContent")]
    public string HtmlContent { get; set; } = string.Empty;

    [JsonPropertyName("textContent")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TextContent { get; set; }

    [JsonPropertyName("tags")]
    public List<string> Tags { get; set; } = [];
}

public sealed class BrevoContact
{
    [JsonPropertyName("email")]
    public string Email { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; set; }
}

public sealed class BrevoResponse
{
    [JsonPropertyName("messageId")]
    public string? MessageId { get; set; }
}
