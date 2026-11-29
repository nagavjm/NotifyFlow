using Microsoft.EntityFrameworkCore;
using NotifyFlow.Email.Application.Interfaces;
using NotifyFlow.Email.Domain.Enums;
using NotifyFlow.Email.Infrastructure.Persistence;

namespace NotifyFlow.Email.Infrastructure.Services;

public sealed class EmailQueryService : IEmailQueryService
{
    private readonly EmailDbContext _dbContext;

    public EmailQueryService(EmailDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PagedResult<EmailSummaryDto>> SearchAsync(
        string? search,
        string? status,
        string? sourceService,
        DateTime? fromUtc,
        DateTime? toUtc,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.EmailRequests.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(e =>
                e.RecipientEmail.Contains(term) ||
                e.EmailRequestId.Contains(term) ||
                e.TemplateCode.Contains(term) ||
                (e.ProviderMessageId != null && e.ProviderMessageId.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<EmailStatus>(status, true, out var parsedStatus))
        {
            query = query.Where(e => e.Status == parsedStatus);
        }

        if (!string.IsNullOrWhiteSpace(sourceService))
        {
            query = query.Where(e => e.SourceService == sourceService);
        }

        if (fromUtc.HasValue)
        {
            query = query.Where(e => e.CreatedAtUtc >= fromUtc.Value);
        }

        if (toUtc.HasValue)
        {
            query = query.Where(e => e.CreatedAtUtc <= toUtc.Value);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(e => e.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(e => new EmailSummaryDto(
                e.Id,
                e.EmailRequestId,
                e.SourceService,
                e.TemplateCode,
                e.RecipientEmail,
                e.Status.ToString(),
                e.ProviderMessageId,
                e.RetryCount,
                e.CreatedAtUtc,
                e.SubmittedAtUtc,
                e.DeliveredAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<EmailSummaryDto>(items, total, page, pageSize);
    }

    public async Task<EmailDetailDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.EmailRequests
            .AsNoTracking()
            .Include(e => e.Attempts)
            .Include(e => e.AuditLogs)
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

        if (entity is null)
        {
            return null;
        }

        var events = await _dbContext.EmailProviderEvents
            .AsNoTracking()
            .Where(ev =>
                ev.EmailRequestId == entity.EmailRequestId ||
                (entity.ProviderMessageId != null && ev.ProviderMessageId == entity.ProviderMessageId))
            .OrderByDescending(ev => ev.EventTimestampUtc)
            .Select(ev => new EmailEventDto(ev.ProviderEventId, ev.EventType, ev.EventTimestampUtc, ev.IsProcessed))
            .ToListAsync(cancellationToken);

        return new EmailDetailDto(
            entity.Id,
            entity.EmailRequestId,
            entity.EventId,
            entity.SourceService,
            entity.TemplateCode,
            entity.RecipientEmail,
            entity.Status.ToString(),
            entity.ProviderMessageId,
            entity.RenderedSubject,
            entity.RenderedHtml,
            entity.LastError,
            entity.CorrelationId,
            entity.CreatedAtUtc,
            entity.SubmittedAtUtc,
            entity.DeliveredAtUtc,
            entity.Attempts
                .OrderByDescending(a => a.StartedAtUtc)
                .Select(a => new EmailAttemptDto(
                    a.AttemptId,
                    a.ProviderName,
                    a.Status.ToString(),
                    a.HttpStatusCode,
                    a.ProviderMessageId,
                    a.ErrorMessage,
                    a.StartedAtUtc,
                    a.CompletedAtUtc))
                .ToList(),
            events,
            entity.AuditLogs
                .OrderByDescending(l => l.CreatedAtUtc)
                .Select(l => new EmailAuditLogDto(l.Action, l.PreviousStatus, l.NewStatus, l.Actor, l.Notes, l.CreatedAtUtc))
                .ToList());
    }
}
