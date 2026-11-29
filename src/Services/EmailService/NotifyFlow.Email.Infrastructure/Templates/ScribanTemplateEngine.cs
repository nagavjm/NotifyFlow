using System.Text.Json;
using NotifyFlow.Email.Application.Interfaces;
using Scriban;
using Scriban.Runtime;

namespace NotifyFlow.Email.Infrastructure.Templates;

public sealed class ScribanTemplateEngine : ITemplateEngine
{
    public TemplateValidationResult Validate(string subjectTemplate, string htmlTemplate, string? textTemplate)
    {
        var errors = new List<string>();

        ValidatePart("Subject", subjectTemplate, errors);
        ValidatePart("Html", htmlTemplate, errors);
        if (!string.IsNullOrWhiteSpace(textTemplate))
        {
            ValidatePart("Text", textTemplate, errors);
        }

        return new TemplateValidationResult(errors.Count == 0, errors);
    }

    public RenderedTemplate Render(string subjectTemplate, string htmlTemplate, string? textTemplate, IDictionary<string, object?> data)
    {
        var scriptObject = new ScriptObject();
        foreach (var kvp in data)
        {
            scriptObject.Add(kvp.Key, NormalizeValue(kvp.Value));
        }

        var context = new TemplateContext();
        context.PushGlobal(scriptObject);

        var subject = RenderPart(subjectTemplate, context);
        var html = RenderPart(htmlTemplate, context);
        var text = string.IsNullOrWhiteSpace(textTemplate) ? null : RenderPart(textTemplate, context);

        return new RenderedTemplate(subject, html, text);
    }

    private static void ValidatePart(string name, string content, List<string> errors)
    {
        var parsed = Template.Parse(content);
        if (parsed.HasErrors)
        {
            foreach (var msg in parsed.Messages)
            {
                errors.Add($"{name}: {msg}");
            }
        }
    }

    private static string RenderPart(string content, TemplateContext context)
    {
        var parsed = Template.Parse(content);
        if (parsed.HasErrors)
        {
            throw new InvalidOperationException($"Invalid Scriban template: {string.Join("; ", parsed.Messages)}");
        }
        return parsed.Render(context);
    }

    private static object? NormalizeValue(object? value) => value switch
    {
        JsonElement el => el.ValueKind switch
        {
            JsonValueKind.String => el.GetString(),
            JsonValueKind.Number => el.TryGetInt64(out var l) ? l : el.GetDouble(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null,
            _ => el.ToString()
        },
        _ => value
    };
}
