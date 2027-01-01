using Microsoft.EntityFrameworkCore;
using SpaceWeather.Messaging;

namespace Integration.Tests.Messaging;

/// <summary>The database of a small test service: one table of its own plus the messaging tables.</summary>
public sealed class TestDbContext(DbContextOptions<TestDbContext> options) : DbContext(options)
{
    public DbSet<StoredWarning> Warnings => Set<StoredWarning>();

    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    public DbSet<ProcessedMessage> Processed => Set<ProcessedMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.AddMessagingTables();
}

/// <summary>One row per handled event. WarningId is not unique, so handling an event twice shows two rows.</summary>
public sealed class StoredWarning
{
    public int Id { get; set; }

    public Guid WarningId { get; set; }
}
