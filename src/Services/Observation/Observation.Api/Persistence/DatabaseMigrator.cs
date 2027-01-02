using Microsoft.EntityFrameworkCore;

namespace Observation.Api.Persistence;

/// <summary>Creates or updates the tables at startup, before the other workers and the web server start.</summary>
internal sealed class DatabaseMigrator(IServiceScopeFactory scopes) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ObservationDbContext>().Database;
        if (string.IsNullOrEmpty(database.GetConnectionString()))
        {
            throw new InvalidOperationException("The setting ConnectionStrings:Observation is missing.");
        }

        await database.MigrateAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
