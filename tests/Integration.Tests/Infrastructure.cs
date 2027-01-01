using System.Net;
using System.Net.Sockets;
using Npgsql;
using RabbitMQ.Client;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace Integration.Tests;

/// <summary>A real PostgreSQL and a real RabbitMQ in Docker, started once per test class.</summary>
public sealed class Infrastructure : IAsyncLifetime
{
    public const string RabbitMqUser = "test";
    public const string RabbitMqPassword = "test-only";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RabbitMqContainer _rabbitMq;

    public Infrastructure()
    {
        // Docker gives a random port a new number after a restart, so the port is chosen here.
        RabbitMqPort = FindFreePort();
        _rabbitMq = new RabbitMqBuilder("rabbitmq:4-management-alpine")
            .WithHostname("rabbitmq")
            .WithUsername(RabbitMqUser)
            .WithPassword(RabbitMqPassword)
            .WithPortBinding(RabbitMqPort, 5672)
            .Build();
    }

    public int RabbitMqPort { get; }

    public async ValueTask InitializeAsync() =>
        await Task.WhenAll(_postgres.StartAsync(), _rabbitMq.StartAsync());

    public async ValueTask DisposeAsync()
    {
        await _rabbitMq.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    public string ConnectionStringFor(string database) =>
        new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString()) { Database = database }.ConnectionString;

    public Task StopRabbitMqAsync() => _rabbitMq.StopAsync();

    public Task StartRabbitMqAsync() => _rabbitMq.StartAsync();

    /// <summary>Opens a direct connection, to look at queues without the library under test.</summary>
    public async Task UseChannelAsync(Func<IChannel, Task> action)
    {
        var factory = new ConnectionFactory
        {
            HostName = "127.0.0.1",
            Port = RabbitMqPort,
            UserName = RabbitMqUser,
            Password = RabbitMqPassword,
        };
        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true));
        await action(channel);
    }

    private static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
