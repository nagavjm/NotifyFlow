namespace NotifyFlow.Email.Application.Interfaces;

public sealed record RenderedTemplate(string Subject, string HtmlBody, string? TextBody);

public sealed record TemplateValidationResult(bool IsValid, IReadOnlyList<string> Errors);

public interface ITemplateEngine
{
    TemplateValidationResult Validate(string subjectTemplate, string htmlTemplate, string? textTemplate);
    RenderedTemplate Render(string subjectTemplate, string htmlTemplate, string? textTemplate, IDictionary<string, object?> data);
}
