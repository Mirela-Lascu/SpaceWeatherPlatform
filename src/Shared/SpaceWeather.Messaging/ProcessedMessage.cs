using Microsoft.EntityFrameworkCore;

namespace SpaceWeather.Messaging;

/// <summary>Remembers that this service already processed a message.</summary>
public sealed class ProcessedMessage
{
    // For EF Core.
    private ProcessedMessage()
    {
    }

    public Guid MessageId { get; private set; }

    public DateTimeOffset ProcessedAt { get; private set; }

    /// <summary>
    /// Writes the ID in the current transaction. Returns false if it is already there.
    /// One statement checks and writes, so two copies arriving together cannot both succeed.
    /// </summary>
    internal static async Task<bool> TryAddAsync(
        DbContext database, Guid messageId, CancellationToken cancellationToken)
    {
        var addedRows = await database.Database.ExecuteSqlAsync(
            $"INSERT INTO processed_messages (message_id, processed_at) VALUES ({messageId}, now()) ON CONFLICT DO NOTHING",
            cancellationToken);
        return addedRows == 1;
    }
}
