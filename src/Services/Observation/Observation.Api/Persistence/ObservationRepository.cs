using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Observation.Core;
using SpaceWeather.Contracts.Events;
using SpaceWeather.Messaging;

namespace Observation.Api.Persistence;

internal sealed class ObservationRepository(ObservationDbContext database, TimeProvider clock) : IObservationRepository
{
    public Task<int> SaveKpReadingsAsync(IReadOnlyList<KpReading> readings, CancellationToken cancellationToken) =>
        SaveAsync(readings, reading => reading.Time, since => reading => reading.Time >= since,
            reading => reading.Time, Dataset.KpIndex, cancellationToken);

    public Task<int> SaveKpForecastAsync(IReadOnlyList<KpForecastEntry> forecast, CancellationToken cancellationToken) =>
        SaveAsync(forecast, entry => entry.Time, since => entry => entry.Time >= since,
            entry => entry.Time, Dataset.KpForecast, cancellationToken);

    public Task<int> SaveSolarWindAsync(IReadOnlyList<SolarWindSample> samples, CancellationToken cancellationToken) =>
        SaveAsync(samples, sample => sample.Time, since => sample => sample.Time >= since,
            sample => sample.Time, Dataset.SolarWind, cancellationToken);

    public Task<int> SaveNoaaAlertsAsync(IReadOnlyList<NoaaAlert> alerts, CancellationToken cancellationToken) =>
        SaveAsync(alerts, alert => alert.IssuedAt, since => alert => alert.IssuedAt >= since,
            alert => (alert.IssuedAt, alert.ProductId), Dataset.NoaaAlerts, cancellationToken);

    public async Task<IReadOnlyList<KpReading>> GetKpReadingsAsync(
        DateTimeOffset since, CancellationToken cancellationToken) =>
        await database.Set<KpReading>().AsNoTracking()
            .Where(reading => reading.Time >= since).OrderBy(reading => reading.Time)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<KpForecastEntry>> GetKpForecastAsync(
        DateTimeOffset since, CancellationToken cancellationToken) =>
        await database.Set<KpForecastEntry>().AsNoTracking()
            .Where(entry => entry.Time >= since).OrderBy(entry => entry.Time)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SolarWindSample>> GetSolarWindAsync(
        DateTimeOffset since, CancellationToken cancellationToken) =>
        await database.Set<SolarWindSample>().AsNoTracking()
            .Where(sample => sample.Time >= since).OrderBy(sample => sample.Time)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<NoaaAlert>> GetNoaaAlertsAsync(
        DateTimeOffset since, CancellationToken cancellationToken) =>
        await database.Set<NoaaAlert>().AsNoTracking()
            .Where(alert => alert.IssuedAt >= since).OrderBy(alert => alert.IssuedAt).ThenBy(alert => alert.ProductId)
            .ToListAsync(cancellationToken);

    /// <summary>
    /// NOAA sends the same records again and again, and sometimes corrects them. This compares the download
    /// with the stored records of the same time span and saves only the differences.
    /// </summary>
    private async Task<int> SaveAsync<TRecord, TKey>(
        IReadOnlyList<TRecord> downloaded,
        Func<TRecord, DateTimeOffset> timeOf,
        Func<DateTimeOffset, Expression<Func<TRecord, bool>>> since,
        Func<TRecord, TKey> keyOf,
        Dataset dataset,
        CancellationToken cancellationToken)
        where TRecord : class
        where TKey : notnull
    {
        if (downloaded.Count == 0)
        {
            return 0;
        }

        var records = database.Set<TRecord>();
        var stored = await records.AsNoTracking()
            .Where(since(downloaded.Min(timeOf)))
            .ToDictionaryAsync(keyOf, cancellationToken);

        var changes = 0;
        foreach (var record in downloaded.DistinctBy(keyOf))
        {
            if (!stored.TryGetValue(keyOf(record), out var old))
            {
                records.Add(record);
                changes++;
            }
            else if (!old.Equals(record))
            {
                records.Update(record);
                changes++;
            }
        }

        if (changes > 0)
        {
            database.AddToOutbox(new ObservationsRecorded([dataset]), clock.GetUtcNow());
            await database.SaveChangesAsync(cancellationToken);
        }

        return changes;
    }
}
