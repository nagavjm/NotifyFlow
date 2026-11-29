using Microsoft.EntityFrameworkCore;
using NotifyFlow.Email.Domain.Entities;

namespace NotifyFlow.Email.Infrastructure.Persistence;

public sealed class EmailDbContext : DbContext
{
    public EmailDbContext(DbContextOptions<EmailDbContext> options) : base(options) { }

    public DbSet<EmailRequest> EmailRequests => Set<EmailRequest>();
    public DbSet<EmailTemplate> EmailTemplates => Set<EmailTemplate>();
    public DbSet<EmailProviderAttempt> EmailProviderAttempts => Set<EmailProviderAttempt>();
    public DbSet<EmailProviderEvent> EmailProviderEvents => Set<EmailProviderEvent>();
    public DbSet<EmailAuditLog> EmailAuditLogs => Set<EmailAuditLog>();
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();
    public DbSet<DailyEmailQuota> DailyEmailQuota => Set<DailyEmailQuota>();
    public DbSet<EmailQuotaReservation> EmailQuotaReservations => Set<EmailQuotaReservation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<EmailRequest>(entity =>
        {
            entity.ToTable("EmailRequests");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.EmailRequestId).HasMaxLength(64).IsRequired();
            entity.HasIndex(x => x.EmailRequestId).IsUnique();
            entity.Property(x => x.EventId).HasMaxLength(64).IsRequired();
            entity.HasIndex(x => x.EventId).IsUnique();
            entity.Property(x => x.SourceService).HasMaxLength(100).IsRequired();
            entity.Property(x => x.TemplateCode).HasMaxLength(100).IsRequired();
            entity.Property(x => x.RecipientEmail).HasMaxLength(320).IsRequired();
            entity.Property(x => x.ProviderMessageId).HasMaxLength(200);
            entity.HasIndex(x => x.ProviderMessageId);
            entity.Property(x => x.CorrelationId).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.HasIndex(x => new { x.Status, x.CreatedAtUtc });
            entity.Property(x => x.RowVersion).IsRowVersion();
        });

        modelBuilder.Entity<EmailTemplate>(entity =>
        {
            entity.ToTable("EmailTemplates");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TemplateCode).HasMaxLength(100).IsRequired();
            entity.HasIndex(x => new { x.TemplateCode, x.Version }).IsUnique();
            entity.Property(x => x.Name).HasMaxLength(200).IsRequired();
            entity.Property(x => x.SubjectTemplate).HasMaxLength(500).IsRequired();
            entity.Property(x => x.HtmlTemplate).IsRequired();
            entity.Property(x => x.CreatedBy).HasMaxLength(200).IsRequired();
        });

        modelBuilder.Entity<EmailProviderAttempt>(entity =>
        {
            entity.ToTable("EmailProviderAttempts");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.AttemptId).HasMaxLength(64).IsRequired();
            entity.HasIndex(x => x.AttemptId).IsUnique();
            entity.Property(x => x.ProviderName).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.ProviderMessageId).HasMaxLength(200);
            entity.Property(x => x.CorrelationId).HasMaxLength(64).IsRequired();
            entity.HasOne(x => x.EmailRequest)
                  .WithMany(r => r.Attempts)
                  .HasForeignKey(x => x.EmailRequestId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EmailProviderEvent>(entity =>
        {
            entity.ToTable("EmailProviderEvents");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ProviderEventId).HasMaxLength(128).IsRequired();
            entity.HasIndex(x => x.ProviderEventId).IsUnique();
            entity.Property(x => x.ProviderName).HasMaxLength(64).IsRequired();
            entity.Property(x => x.EventType).HasMaxLength(64).IsRequired();
            entity.Property(x => x.ProviderMessageId).HasMaxLength(200);
            entity.HasIndex(x => x.ProviderMessageId);
            entity.Property(x => x.EmailRequestId).HasMaxLength(64);
            entity.Property(x => x.RecipientEmail).HasMaxLength(320);
            entity.HasIndex(x => new { x.IsProcessed, x.ReceivedAtUtc });
        });

        modelBuilder.Entity<EmailAuditLog>(entity =>
        {
            entity.ToTable("EmailAuditLogs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Action).HasMaxLength(64).IsRequired();
            entity.Property(x => x.PreviousStatus).HasMaxLength(32);
            entity.Property(x => x.NewStatus).HasMaxLength(32);
            entity.Property(x => x.Actor).HasMaxLength(200).IsRequired();
            entity.Property(x => x.CorrelationId).HasMaxLength(64).IsRequired();
            entity.HasOne(x => x.EmailRequest)
                  .WithMany(r => r.AuditLogs)
                  .HasForeignKey(x => x.EmailRequestId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ProcessedMessage>(entity =>
        {
            entity.ToTable("ProcessedMessages");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.MessageId).HasMaxLength(128).IsRequired();
            entity.Property(x => x.ConsumerName).HasMaxLength(100).IsRequired();
            entity.HasIndex(x => new { x.MessageId, x.ConsumerName }).IsUnique();
        });

        modelBuilder.Entity<DailyEmailQuota>(entity =>
        {
            entity.ToTable("DailyEmailQuota");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.QuotaDateUtc).IsUnique();
            entity.Property(x => x.RowVersion).IsRowVersion();
        });

        modelBuilder.Entity<EmailQuotaReservation>(entity =>
        {
            entity.ToTable("EmailQuotaReservations");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ReservationId).HasMaxLength(64).IsRequired();
            entity.HasIndex(x => x.ReservationId).IsUnique();
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.HasOne(x => x.EmailRequest)
                  .WithMany()
                  .HasForeignKey(x => x.EmailRequestId)
                  .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
