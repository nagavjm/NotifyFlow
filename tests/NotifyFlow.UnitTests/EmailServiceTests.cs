using System.Net;
using System.Net.Http;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NotifyFlow.Email.Application.Interfaces;
using NotifyFlow.Email.Infrastructure.Persistence;
using NotifyFlow.Email.Infrastructure.Providers;
using NotifyFlow.Email.Infrastructure.Templates;

namespace NotifyFlow.UnitTests;

public sealed class EmailServiceTests
{
    private sealed class StubHttpHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _handler;

        public StubHttpHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
        {
            _handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => _handler(request, cancellationToken);
    }

    [Fact]
    public void ScribanTemplateEngine_RendersSubjectAndHtml()
    {
        var engine = new ScribanTemplateEngine();
        var rendered = engine.Render(
            "Hello {{ userName }}",
            "<p>Welcome to {{ department }}</p>",
            "Welcome to {{ department }}",
            new Dictionary<string, object?> { ["userName"] = "Nagarajan", ["department"] = "Architecture" });

        Assert.Equal("Hello Nagarajan", rendered.Subject);
        Assert.Equal("<p>Welcome to Architecture</p>", rendered.HtmlBody);
        Assert.Equal("Welcome to Architecture", rendered.TextBody);
    }

    [Fact]
    public async Task TemplateService_CreateVersion_IncrementsVersionAndDeactivatesPrevious()
    {
        var options = new DbContextOptionsBuilder<EmailDbContext>()
            .UseInMemoryDatabase(nameof(TemplateService_CreateVersion_IncrementsVersionAndDeactivatesPrevious))
            .Options;
        await using var db = new EmailDbContext(options);
        var svc = new TemplateService(db, new ScribanTemplateEngine());

        var v1 = await svc.CreateVersionAsync(new CreateTemplateRequest("CUSTOM_NOTE", "Custom", "Hi {{ name }}", "<p>{{ name }}</p>", null), "Admin");
        var v2 = await svc.CreateVersionAsync(new CreateTemplateRequest("CUSTOM_NOTE", "Custom v2", "Hello {{ name }}", "<p>v2 {{ name }}</p>", null), "Admin");

        Assert.Equal(1, v1.Version);
        Assert.Equal(2, v2.Version);
        var versions = await svc.GetVersionsAsync("CUSTOM_NOTE");
        Assert.Single(versions.Where(v => v.IsActive));
        Assert.Equal(2, versions.Single(v => v.IsActive).Version);
    }

    [Theory]
    [InlineData(HttpStatusCode.Created, "{\"messageId\":\"<brevo-123>\"}", ProviderOutcomeType.Succeeded)]
    [InlineData(HttpStatusCode.TooManyRequests, "{\"message\":\"rate limit\"}", ProviderOutcomeType.RateLimited)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "Service Unavailable", ProviderOutcomeType.TransientFailure)]
    [InlineData(HttpStatusCode.BadRequest, "{\"message\":\"invalid email\"}", ProviderOutcomeType.PermanentFailure)]
    public async Task BrevoEmailProvider_ClassifiesHttpResponses(HttpStatusCode statusCode, string body, ProviderOutcomeType expected)
    {
        var handler = new StubHttpHandler((_, _) => Task.FromResult(new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        }));

        var client = new HttpClient(handler) { BaseAddress = new Uri("https://api.brevo.com/") };
        var opts = Options.Create(new BrevoOptions { ApiKey = "test-key", SenderEmail = "noreply@notifyflow.local" });
        var provider = new BrevoEmailProvider(client, opts, NullLogger<BrevoEmailProvider>.Instance);

        var result = await provider.SendAsync(new EmailSendRequest("req-1", "att-1", "user@gmail.com", "Subj", "<p>Hi</p>", null, "EmployeeService", "corr-1"));

        Assert.Equal(expected, result.Outcome);
        if (expected == ProviderOutcomeType.Succeeded)
        {
            Assert.Equal("<brevo-123>", result.ProviderMessageId);
        }
    }

    [Fact]
    public async Task BrevoEmailProvider_HttpTimeout_ReturnsAmbiguousOutcome()
    {
        var handler = new StubHttpHandler((_, _) => throw new TaskCanceledException("HttpClient timeout"));
        var client = new HttpClient(handler) { BaseAddress = new Uri("https://api.brevo.com/") };
        var opts = Options.Create(new BrevoOptions { ApiKey = "test-key", SenderEmail = "noreply@notifyflow.local" });
        var provider = new BrevoEmailProvider(client, opts, NullLogger<BrevoEmailProvider>.Instance);

        var result = await provider.SendAsync(new EmailSendRequest("req-2", "att-2", "user@gmail.com", "Subj", "<p>Hi</p>", null, "EmployeeService", "corr-2"));

        Assert.Equal(ProviderOutcomeType.Ambiguous, result.Outcome);
    }
}
