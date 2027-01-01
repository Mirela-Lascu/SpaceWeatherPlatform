using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using SpaceWeather.Contracts;
using SpaceWeather.Contracts.Events;
using SpaceWeather.Messaging;

namespace Integration.Tests.Messaging;

/// <summary>
/// A small service with its own database and queue, built with the messaging library exactly as the
/// real services are. It can be stopped and started again, and keeps its data.
/// </summary>
public sealed class TestService : IAsyncDisposable
{
    public const int MaxAttempts = 3;

    private readonly Infrastructure _infrastructure;
    private readonly bool _consumes;
    private readonly string _name = $"test_{Guid.NewGuid():N}";
    private IHost? _host;

    private TestService(Infrastructure infrastructure, bool consumes)
    {
        _infrastructure = infrastructure;
        _consumes = consumes;
    }

    public HandlerBehaviour Behaviour { get; } = new();

    public string Queue => _name;

    public string DeadLetterQueue => $"{_name}.dead-letter";

    public static async Task<TestService> CreateAsync(Infrastructure infrastructure, bool consumes)
    {
        var service = new TestService(infrastructure, consumes);
        await using (var database = service.OpenDatabase())
        {
            await database.Database.EnsureCreatedAsync();
        }

        await service.StartAsync();
        return service;
    }

    public async Task StartAsync()
    {
        var builder = Host.CreateEmptyApplicationBuilder(null);
        builder.Logging.AddSimpleConsole().SetMinimumLevel(LogLevel.Error);
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RabbitMq:Host"] = "127.0.0.1",
            ["RabbitMq:Port"] = _infrastructure.RabbitMqPort.ToString(),
            ["RabbitMq:User"] = Infrastructure.RabbitMqUser,
            ["RabbitMq:Password"] = Infrastructure.RabbitMqPassword,
            ["RabbitMq:MaxAttempts"] = MaxAttempts.ToString(),
            ["RabbitMq:RetryDelay"] = "00:00:00.200",
            ["RabbitMq:OutboxInterval"] = "00:00:00.100",
            ["RabbitMq:ReconnectDelay"] = "00:00:00.500",
        });
        builder.Services.AddSingleton(Behaviour);
        builder.Services.AddDbContext<TestDbContext>(options => Configure(options));
        builder.Services.AddMessaging<TestDbContext>(builder.Configuration.GetSection("RabbitMq"));
        if (_consumes)
        {
            builder.Services.AddMessageConsumer(
                Queue, handlers => handlers.Handle<WarningIssued, StoreWarningHandler>());
        }

        _host = builder.Build();
        await _host.StartAsync();
        if (_consumes)
        {
            await Eventually.BecomesTrueAsync(IsReadingAsync, "the service reads its queue");
        }
    }

    public async Task StopAsync()
    {
        if (_host is not null)
        {
            await _host.StopAsync();
            await ((IAsyncDisposable)_host).DisposeAsync();
            _host = null;
        }
    }

    /// <summary>Publishes the way real services do: through the outbox. Returns the warning ID.</summary>
    public async Task<Guid> SaveWarningAsync()
    {
        var warning = NewWarning();
        await using var database = OpenDatabase();
        database.AddToOutbox(warning, DateTimeOffset.UtcNow);
        await database.SaveChangesAsync();
        return warning.WarningId;
    }

    /// <summary>Puts a message directly in a queue, without the outbox.</summary>
    public Task SendDirectlyAsync(string queue, string body) =>
        _infrastructure.UseChannelAsync(async channel => await channel.BasicPublishAsync(
            string.Empty, queue, mandatory: true, new BasicProperties { Persistent = true },
            Encoding.UTF8.GetBytes(body)));

    public Task<int> ReplayDeadLettersAsync() =>
        _host!.Services.GetRequiredService<DeadLetterReplayer>().ReplayAsync(CancellationToken.None);

    public async Task<List<Guid>> HandledWarningsAsync()
    {
        await using var database = OpenDatabase();
        return await database.Warnings.OrderBy(row => row.Id).Select(row => row.WarningId).ToListAsync();
    }

    public async Task<int> OutboxCountAsync()
    {
        await using var database = OpenDatabase();
        return await database.Outbox.CountAsync();
    }

    public async Task<int> ProcessedCountAsync()
    {
        await using var database = OpenDatabase();
        return await database.Processed.CountAsync();
    }

    public async Task<uint> MessageCountAsync(string queue)
    {
        uint count = 0;
        await _infrastructure.UseChannelAsync(async channel => count = await channel.MessageCountAsync(queue));
        return count;
    }

    /// <summary>Waits for exactly these warnings, in any order: a repeated or extra one fails the test.</summary>
    public async Task WaitForWarningsAsync(params Guid[] expected)
    {
        await Eventually.BecomesTrueAsync(
            async () => (await HandledWarningsAsync()).Count >= expected.Length, "the warnings are handled");
        Assert.Equal(expected.Order(), (await HandledWarningsAsync()).Order());
    }

    public Task WaitForEmptyOutboxAsync() =>
        Eventually.BecomesTrueAsync(async () => await OutboxCountAsync() == 0, "the outbox is empty");

    public Task WaitForDeadLettersAsync(uint count) =>
        Eventually.BecomesTrueAsync(
            async () => await MessageCountAsync(DeadLetterQueue) == count, $"{count} dead letters");

    public TestDbContext OpenDatabase()
    {
        var options = new DbContextOptionsBuilder<TestDbContext>();
        Configure(options);
        return new TestDbContext(options.Options);
    }

    public static WarningIssued NewWarning() => new(
        Guid.NewGuid(), WarningKind.Alert, StormLevel.G2, "Observed Kp 5.67",
        DateTimeOffset.UtcNow.AddHours(3), IsDrill: false);

    public static string NewMessage(WarningIssued warning) =>
        JsonSerializer.Serialize(EventEnvelope.Create(warning, DateTimeOffset.UtcNow), ContractJson.Options);

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        if (_consumes)
        {
            // Otherwise the events of later tests would also arrive in these queues.
            await _infrastructure.UseChannelAsync(async channel =>
            {
                await channel.QueueDeleteAsync(Queue);
                await channel.QueueDeleteAsync($"{Queue}.retry");
                await channel.QueueDeleteAsync(DeadLetterQueue);
            });
        }
    }

    private async Task<bool> IsReadingAsync()
    {
        try
        {
            uint consumers = 0;
            await _infrastructure.UseChannelAsync(async channel => consumers = await channel.ConsumerCountAsync(Queue));
            return consumers == 1;
        }
        catch (RabbitMQ.Client.Exceptions.OperationInterruptedException)
        {
            return false; // The queue does not exist yet.
        }
    }

    private void Configure(DbContextOptionsBuilder options) =>
        options.UseNpgsql(_infrastructure.ConnectionStringFor(_name));
}

public static class Eventually
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>Waits until a condition is true, because messages arrive after an unknown short time.</summary>
    public static async Task BecomesTrueAsync(Func<Task<bool>> condition, string description)
    {
        var watch = Stopwatch.StartNew();
        while (!await condition())
        {
            Assert.True(watch.Elapsed < Timeout, $"Did not happen in {Timeout.TotalSeconds} s: {description}");
            await Task.Delay(100);
        }
    }
}
