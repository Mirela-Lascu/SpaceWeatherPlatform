using Microsoft.EntityFrameworkCore;
using SpaceWeather.Contracts.Events;

namespace SpaceWeather.Messaging;

public static class MessagingDatabaseExtensions
{
    /// <summary>Adds the outbox and processed-message tables. Call it in OnModelCreating.</summary>
    public static ModelBuilder AddMessagingTables(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxMessage>(table =>
        {
            table.ToTable("outbox_messages");
            table.HasKey(message => message.Id);
            table.Property(message => message.Id).HasColumnName("id").ValueGeneratedOnAdd();
            table.Property(message => message.MessageId).HasColumnName("message_id");
            table.Property(message => message.RoutingKey).HasColumnName("routing_key");
            table.Property(message => message.Body).HasColumnName("body");
        });

        modelBuilder.Entity<ProcessedMessage>(table =>
        {
            table.ToTable("processed_messages");
            table.HasKey(message => message.MessageId);
            table.Property(message => message.MessageId).HasColumnName("message_id").ValueGeneratedNever();
            table.Property(message => message.ProcessedAt).HasColumnName("processed_at");
        });

        return modelBuilder;
    }

    /// <summary>
    /// Adds an event to the outbox. SaveChanges then saves it in the same transaction as the other
    /// changes, and a worker sends it afterwards.
    /// </summary>
    public static void AddToOutbox<TEvent>(this DbContext database, TEvent data, DateTimeOffset occurredAt)
        where TEvent : IEvent =>
        database.Set<OutboxMessage>().Add(OutboxMessage.Create(data, occurredAt));
}
