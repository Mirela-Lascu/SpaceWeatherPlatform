namespace Observation.Core;

/// <summary>
/// Stores and reads the measurements. Each Save method adds new records, updates changed ones and returns
/// how many there were. If there were any, it also saves the event that announces them, in the same transaction.
/// </summary>
public interface IObservationRepository
{
    Task<int> SaveKpReadingsAsync(IReadOnlyList<KpReading> readings, CancellationToken cancellationToken);

    Task<int> SaveKpForecastAsync(IReadOnlyList<KpForecastEntry> forecast, CancellationToken cancellationToken);

    Task<int> SaveSolarWindAsync(IReadOnlyList<SolarWindSample> samples, CancellationToken cancellationToken);

    Task<int> SaveNoaaAlertsAsync(IReadOnlyList<NoaaAlert> alerts, CancellationToken cancellationToken);

    Task<IReadOnlyList<KpReading>> GetKpReadingsAsync(DateTimeOffset since, CancellationToken cancellationToken);

    Task<IReadOnlyList<KpForecastEntry>> GetKpForecastAsync(DateTimeOffset since, CancellationToken cancellationToken);

    Task<IReadOnlyList<SolarWindSample>> GetSolarWindAsync(DateTimeOffset since, CancellationToken cancellationToken);

    Task<IReadOnlyList<NoaaAlert>> GetNoaaAlertsAsync(DateTimeOffset since, CancellationToken cancellationToken);
}
