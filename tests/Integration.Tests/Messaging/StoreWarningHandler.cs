using SpaceWeather.Contracts.Events;
using SpaceWeather.Messaging;

namespace Integration.Tests.Messaging;

/// <summary>Stores a row for each event, and fails when the test asks for it.</summary>
public sealed class StoreWarningHandler(TestDbContext database, HandlerBehaviour behaviour)
    : IMessageHandler<WarningIssued>
{
    public async Task HandleAsync(EventEnvelope<WarningIssued> message, CancellationToken cancellationToken)
    {
        // Saved before the failure on purpose: the row must disappear when the handler fails.
        database.Warnings.Add(new StoredWarning { WarningId = message.Data.WarningId });
        await database.SaveChangesAsync(cancellationToken);

        behaviour.Attempts++;
        if (behaviour.Attempts <= behaviour.FailuresBeforeSuccess)
        {
            throw new InvalidOperationException("Failure requested by the test.");
        }
    }
}

public sealed class HandlerBehaviour
{
    public const int AlwaysFail = int.MaxValue;

    public int FailuresBeforeSuccess { get; set; }

    public int Attempts { get; set; }
}
