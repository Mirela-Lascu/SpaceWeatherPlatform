using Assessment.Core;
using Microsoft.EntityFrameworkCore;
using SpaceWeather.Messaging;

namespace Assessment.Api.Persistence;

internal sealed class AssessmentRepository(AssessmentDbContext database) : IAssessmentRepository
{
    // Any number works, as long as all copies of this service use the same one.
    private const long IssueLock = 1;

    public async Task SaveAssessmentAsync(StormAssessment assessment, CancellationToken cancellationToken)
    {
        database.Add(assessment);
        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<StormWarning>> IssueWarningsAsync(
        Func<IReadOnlyList<StormWarning>, IReadOnlyList<StormWarning>> decide,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // For an event, the messaging library already opened a transaction and will commit it. A drill has none.
        await using var transaction = database.Database.CurrentTransaction is null
            ? await database.Database.BeginTransactionAsync(cancellationToken)
            : null;

        // PostgreSQL lets one transaction pass and the others wait here until it ends.
        await database.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({IssueLock})", cancellationToken);

        var active = await database.Set<StormWarning>().AsNoTracking()
            .Where(warning => warning.ValidUntil > now)
            .ToListAsync(cancellationToken);
        var issued = decide(active);
        foreach (var warning in issued)
        {
            database.Add(warning);
            database.AddToOutbox(warning.ToEvent(), warning.IssuedAt);
        }

        await database.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return issued;
    }

    public Task<StormAssessment?> GetNewestAssessmentAsync(CancellationToken cancellationToken) =>
        database.Set<StormAssessment>().AsNoTracking()
            .OrderByDescending(assessment => assessment.AssessedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<StormWarning>> GetWarningsAsync(
        DateTimeOffset since, CancellationToken cancellationToken) =>
        await database.Set<StormWarning>().AsNoTracking()
            .Where(warning => warning.IssuedAt >= since).OrderBy(warning => warning.IssuedAt)
            .ToListAsync(cancellationToken);
}
