namespace NotifyFlow.Email.Application.Interfaces;

public sealed record EmailTemplateDto(
    Guid Id,
    string TemplateCode,
    int Version,
    string Name,
    string SubjectTemplate,
    string HtmlTemplate,
    string? TextTemplate,
    bool IsActive,
    string CreatedBy,
    DateTime CreatedAtUtc);

public sealed record CreateTemplateRequest(
    string TemplateCode,
    string Name,
    string SubjectTemplate,
    string HtmlTemplate,
    string? TextTemplate,
    bool ActivateImmediately = true);

public sealed record PreviewTemplateRequest(
    string SubjectTemplate,
    string HtmlTemplate,
    string? TextTemplate,
    Dictionary<string, object?> DynamicData);

public sealed record PreviewTemplateResponse(
    string Subject,
    string HtmlBody,
    string? TextBody);

public interface ITemplateService
{
    Task<IReadOnlyList<EmailTemplateDto>> GetAllActiveAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EmailTemplateDto>> GetVersionsAsync(string templateCode, CancellationToken cancellationToken = default);
    Task<EmailTemplateDto> CreateVersionAsync(CreateTemplateRequest request, string actor, CancellationToken cancellationToken = default);
    Task<EmailTemplateDto> SetActiveStatusAsync(Guid id, bool isActive, CancellationToken cancellationToken = default);
    PreviewTemplateResponse Preview(PreviewTemplateRequest request);
}
