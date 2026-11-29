using Microsoft.EntityFrameworkCore;

namespace NotifyFlow.Common.Outbox;

public static class OutboxModelBuilderExtensions
{
    public static void ConfigureOutboxMessages(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.ToTable("OutboxMessages");
            entity.HasKey(x => x.Id);

            entity.Property(x => x.EventId).HasMaxLength(64).IsRequired();
            entity.HasIndex(x => x.EventId).IsUnique();

            entity.Property(x => x.EventType).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Payload).IsRequired();
            entity.Property(x => x.CorrelationId).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.Property(x => x.LeaseOwner).HasMaxLength(128);
            entity.Property(x => x.LastError).HasMaxLength(2000);

            entity.HasIndex(x => new { x.Status, x.NextAttemptAtUtc, x.LeaseExpiresAtUtc });
        });
    }
}
