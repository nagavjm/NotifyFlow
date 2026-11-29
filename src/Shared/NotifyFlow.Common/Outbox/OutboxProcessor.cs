using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace NotifyFlow.Common.Outbox;

public sealed class OutboxOptions
{
    public int BatchSize { get; set; } = 20;
    public int PollIntervalMs { get; set; } = 1000;
    public int LeaseSeconds { get; set; } = 30;
    public int MaxRetries { get; set; } = 10;
}

public sealed class LoggingTopicMessageTransport : ITopicMessageTransport
{
    private readonly ILogger<LoggingTopicMessageTransport> _logger;

    public LoggingTopicMessageTransport(ILogger<LoggingTopicMessageTransport> logger)
    {
        _logger = logger;
    }

    public Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "Outbox transport staged (Phase 2): EventId={EventId}, EventType={EventType}, CorrelationId={CorrelationId}",
            message.EventId, message.EventType, message.CorrelationId);
        return Task.CompletedTask;
    }
}

public sealed class OutboxProcessor<TDbContext> where TDbContext : DbContext
{
    private static readonly SemaphoreSlim InMemoryClaimLock = new(1, 1);
    private readonly TDbContext _dbContext;
    private readonly ITopicMessageTransport _transport;
    private readonly ILogger<OutboxProcessor<TDbContext>> _logger;
    private readonly string _instanceId = $"{Environment.MachineName}-{Guid.NewGuid():N}"[..32];

    public OutboxProcessor(
        TDbContext dbContext,
        ITopicMessageTransport transport,
        ILogger<OutboxProcessor<TDbContext>> logger)
    {
        _dbContext = dbContext;
        _transport = transport;
        _logger = logger;
    }

    public async Task<int> ProcessBatchAsync(OutboxOptions options, CancellationToken cancellationToken = default)
    {
        var utcNow = DateTime.UtcNow;
        var leaseExpiresAt = utcNow.AddSeconds(options.LeaseSeconds);
        var claimed = await ClaimBatchAsync(options.BatchSize, utcNow, leaseExpiresAt, cancellationToken);

        if (claimed.Count == 0)
        {
            return 0;
        }

        foreach (var message in claimed)
        {
            try
            {
                await _transport.PublishAsync(message, cancellationToken);

                // Never mark Published before transport accepts it
                message.Status = OutboxStatus.Published;
                message.PublishedAtUtc = DateTime.UtcNow;
                message.LeaseOwner = null;
                message.LeaseExpiresAtUtc = null;
                message.LastError = null;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to publish OutboxMessage {EventId} (Retry {RetryCount})", message.EventId, message.RetryCount);
                message.RetryCount += 1;
                message.LeaseOwner = null;
                message.LeaseExpiresAtUtc = null;
                message.LastError = ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message;

                if (message.RetryCount >= options.MaxRetries)
                {
                    message.Status = OutboxStatus.Failed;
                }
                else
                {
                    message.Status = OutboxStatus.Pending;
                    var backoffSeconds = Math.Min(300, Math.Pow(2, message.RetryCount));
                    message.NextAttemptAtUtc = DateTime.UtcNow.AddSeconds(backoffSeconds);
                }
            }

            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return claimed.Count;
    }

    private async Task<List<OutboxMessage>> ClaimBatchAsync(
        int batchSize,
        DateTime utcNow,
        DateTime leaseExpiresAt,
        CancellationToken cancellationToken)
    {
        if (_dbContext.Database.IsRelational())
        {
            // SQL Server-safe atomic claiming with UPDLOCK, READPAST, ROWLOCK
            var sql = """
                ;WITH NextBatch AS (
                    SELECT TOP ({0}) Id
                    FROM OutboxMessages WITH (UPDLOCK, READPAST, ROWLOCK)
                    WHERE (Status = 'Pending' AND (NextAttemptAtUtc IS NULL OR NextAttemptAtUtc <= {1}))
                       OR (Status = 'Processing' AND LeaseExpiresAtUtc IS NOT NULL AND LeaseExpiresAtUtc < {1})
                    ORDER BY CreatedAtUtc
                )
                UPDATE m
                SET Status = 'Processing',
                    LeaseOwner = {2},
                    LeaseExpiresAtUtc = {3}
                OUTPUT INSERTED.*
                FROM OutboxMessages m
                INNER JOIN NextBatch nb ON m.Id = nb.Id;
                """;

            return await _dbContext.Set<OutboxMessage>()
                .FromSqlRaw(sql, batchSize, utcNow, _instanceId, leaseExpiresAt)
                .ToListAsync(cancellationToken);
        }

        await InMemoryClaimLock.WaitAsync(cancellationToken);
        try
        {
            var candidates = await _dbContext.Set<OutboxMessage>()
                .Where(m =>
                    (m.Status == OutboxStatus.Pending && (m.NextAttemptAtUtc == null || m.NextAttemptAtUtc <= utcNow)) ||
                    (m.Status == OutboxStatus.Processing && m.LeaseExpiresAtUtc != null && m.LeaseExpiresAtUtc < utcNow))
                .OrderBy(m => m.CreatedAtUtc)
                .Take(batchSize)
                .ToListAsync(cancellationToken);

            foreach (var msg in candidates)
            {
                msg.Status = OutboxStatus.Processing;
                msg.LeaseOwner = _instanceId;
                msg.LeaseExpiresAtUtc = leaseExpiresAt;
            }

            if (candidates.Count > 0)
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }

            return candidates;
        }
        finally
        {
            InMemoryClaimLock.Release();
        }
    }
}
