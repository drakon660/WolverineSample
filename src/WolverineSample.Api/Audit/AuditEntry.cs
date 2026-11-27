using Microsoft.EntityFrameworkCore;

namespace WolverineSample.Api.Audit;

// Implemented by messages that want something more useful than their type in the audit log.
public interface IAuditable
{
    string AuditSubject { get; }
}

public class AuditEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string MessageType { get; init; }
    public Guid MessageId { get; init; }
    public string? Subject { get; init; }
    public DateTimeOffset StartedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? FinishedAt { get; set; }
    public bool IsSuccess { get; set; }
}

// Separate from OrdersDbContext on purpose: audit rows are saved in their own transaction,
// so a failing (rolled back) handler cannot take its audit row down with it.
public class AuditDbContext(DbContextOptions<AuditDbContext> options) : DbContext(options)
{
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("audit");
        modelBuilder.Entity<AuditEntry>(entry =>
        {
            entry.HasKey(x => x.Id);
            entry.Property(x => x.MessageType).HasMaxLength(200);
            entry.Property(x => x.Subject).HasMaxLength(200);
        });
    }
}
