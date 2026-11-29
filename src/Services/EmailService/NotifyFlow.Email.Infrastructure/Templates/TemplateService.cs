using Microsoft.EntityFrameworkCore;
using NotifyFlow.Common.Exceptions;
using NotifyFlow.Email.Application.Interfaces;
using NotifyFlow.Email.Domain.Entities;
using NotifyFlow.Email.Infrastructure.Persistence;
using NotifyFlow.Messaging.Contracts.Constants;

namespace NotifyFlow.Email.Infrastructure.Templates;

public sealed class TemplateService : ITemplateService
{
    private readonly EmailDbContext _dbContext;
    private readonly ITemplateEngine _engine;

    public TemplateService(EmailDbContext dbContext, ITemplateEngine engine)
    {
        _dbContext = dbContext;
        _engine = engine;
    }

    public async Task<IReadOnlyList<EmailTemplateDto>> GetAllActiveAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.EmailTemplates
            .AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.TemplateCode)
            .Select(t => Map(t))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<EmailTemplateDto>> GetVersionsAsync(string templateCode, CancellationToken cancellationToken = default)
    {
        var normalized = templateCode.Trim().ToUpperInvariant();
        return await _dbContext.EmailTemplates
            .AsNoTracking()
            .Where(t => t.TemplateCode == normalized)
            .OrderByDescending(t => t.Version)
            .Select(t => Map(t))
            .ToListAsync(cancellationToken);
    }

    public async Task<EmailTemplateDto> CreateVersionAsync(CreateTemplateRequest request, string actor, CancellationToken cancellationToken = default)
    {
        var validation = _engine.Validate(request.SubjectTemplate, request.HtmlTemplate, request.TextTemplate);
        if (!validation.IsValid)
        {
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["Template"] = validation.Errors.ToArray()
            });
        }

        var code = request.TemplateCode.Trim().ToUpperInvariant();
        var existing = await _dbContext.EmailTemplates
            .Where(t => t.TemplateCode == code)
            .ToListAsync(cancellationToken);

        var nextVersion = existing.Count == 0 ? 1 : existing.Max(t => t.Version) + 1;

        if (request.ActivateImmediately)
        {
            foreach (var old in existing.Where(t => t.IsActive))
            {
                old.IsActive = false;
                old.UpdatedAtUtc = DateTime.UtcNow;
            }
        }

        var entity = new EmailTemplate
        {
            TemplateCode = code,
            Version = nextVersion,
            Name = request.Name.Trim(),
            SubjectTemplate = request.SubjectTemplate,
            HtmlTemplate = request.HtmlTemplate,
            TextTemplate = request.TextTemplate,
            IsActive = request.ActivateImmediately,
            CreatedBy = actor,
            CreatedAtUtc = DateTime.UtcNow
        };

        _dbContext.EmailTemplates.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Map(entity);
    }

    public async Task<EmailTemplateDto> SetActiveStatusAsync(Guid id, bool isActive, CancellationToken cancellationToken = default)
    {
        var target = await _dbContext.EmailTemplates.FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
            ?? throw new NotFoundException("EmailTemplate", id);

        if (isActive)
        {
            var others = await _dbContext.EmailTemplates
                .Where(t => t.TemplateCode == target.TemplateCode && t.Id != id && t.IsActive)
                .ToListAsync(cancellationToken);
            foreach (var other in others)
            {
                other.IsActive = false;
                other.UpdatedAtUtc = DateTime.UtcNow;
            }
        }

        target.IsActive = isActive;
        target.UpdatedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Map(target);
    }

    public PreviewTemplateResponse Preview(PreviewTemplateRequest request)
    {
        var validation = _engine.Validate(request.SubjectTemplate, request.HtmlTemplate, request.TextTemplate);
        if (!validation.IsValid)
        {
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["Template"] = validation.Errors.ToArray()
            });
        }

        var rendered = _engine.Render(request.SubjectTemplate, request.HtmlTemplate, request.TextTemplate, request.DynamicData);
        return new PreviewTemplateResponse(rendered.Subject, rendered.HtmlBody, rendered.TextBody);
    }

    private static EmailTemplateDto Map(EmailTemplate t) =>
        new(t.Id, t.TemplateCode, t.Version, t.Name, t.SubjectTemplate, t.HtmlTemplate, t.TextTemplate, t.IsActive, t.CreatedBy, t.CreatedAtUtc);
}

public static class DefaultTemplateSeeder
{
    public static async Task SeedDefaultsAsync(EmailDbContext dbContext, CancellationToken cancellationToken = default)
    {
        if (await dbContext.EmailTemplates.AnyAsync(cancellationToken))
        {
            return;
        }

        dbContext.EmailTemplates.AddRange(
            new EmailTemplate
            {
                TemplateCode = TemplateCodes.EmployeeWelcome,
                Version = 1,
                Name = "Employee Welcome Email",
                SubjectTemplate = "Welcome to NotifyFlow, {{ userName }}!",
                HtmlTemplate = "<h1>Welcome, {{ userName }}!</h1><p>You have joined the <strong>{{ department }}</strong> department.</p>",
                TextTemplate = "Welcome, {{ userName }}! You have joined the {{ department }} department.",
                IsActive = true,
                CreatedBy = "System"
            },
            new EmailTemplate
            {
                TemplateCode = TemplateCodes.ProductCreated,
                Version = 1,
                Name = "Product Created Notification",
                SubjectTemplate = "New Product Created: {{ productName }} ({{ sku }})",
                HtmlTemplate = "<h2>Product Created</h2><p><strong>{{ productName }}</strong> (SKU: {{ sku }}) is now listed at \${{ price }}.</p>",
                TextTemplate = "Product Created: {{ productName }} (SKU: {{ sku }}) at ${{ price }}.",
                IsActive = true,
                CreatedBy = "System"
            },
            new EmailTemplate
            {
                TemplateCode = TemplateCodes.TicketCreated,
                Version = 1,
                Name = "Ticket Created Confirmation",
                SubjectTemplate = "[{{ priority }}] Support Ticket Created: {{ title }}",
                HtmlTemplate = "<h2>Support Ticket Received</h2><p>Ticket ID: <code>{{ ticketId }}</code></p><p>Title: {{ title }}</p><p>Priority: <strong>{{ priority }}</strong></p>",
                TextTemplate = "Support Ticket Received ({{ ticketId }}): {{ title }} [{{ priority }}]",
                IsActive = true,
                CreatedBy = "System"
            });

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
