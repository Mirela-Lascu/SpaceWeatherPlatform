using Assessment.Core;
using SpaceWeather.Contracts.Events;
using SpaceWeather.Messaging;

namespace Assessment.Api.Messaging;

/// <summary>
/// New data was stored, so the rules are checked again. If Observation does not answer, this throws and
/// the message is tried again later.
/// </summary>
internal sealed class ObservationsRecordedHandler(
    AssessmentService service, ILogger<ObservationsRecordedHandler> logger) : IMessageHandler<ObservationsRecorded>
{
    public async Task HandleAsync(EventEnvelope<ObservationsRecorded> message, CancellationToken cancellationToken)
    {
        foreach (var warning in await service.AssessAsync(cancellationToken))
        {
            logger.LogWarning(
                "Issued {Kind} {Level}: {Reason}. Valid until {ValidUntil:u}",
                warning.Kind, warning.Level, warning.Reason, warning.ValidUntil);
        }
    }
}
