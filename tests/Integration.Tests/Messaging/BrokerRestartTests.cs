namespace Integration.Tests.Messaging;

/// <summary>
/// Stops and starts the real broker. A separate class has its own broker, so these slow tests can run
/// at the same time as the others.
/// </summary>
public class BrokerRestartTests(Infrastructure infrastructure) : IClassFixture<Infrastructure>
{
    [Fact]
    public async Task Events_survive_a_broker_restart()
    {
        await using var consumer = await TestService.CreateAsync(infrastructure, consumes: true);
        await using var publisher = await TestService.CreateAsync(infrastructure, consumes: false);

        // The first event waits in the queue, because its consumer is down.
        await consumer.StopAsync();
        var inQueue = await publisher.SaveWarningAsync();
        await publisher.WaitForEmptyOutboxAsync();
        Assert.Equal(1u, await consumer.MessageCountAsync(consumer.Queue));

        // The second event waits in the outbox, because the broker is down.
        await infrastructure.StopRabbitMqAsync();
        var inOutbox = await publisher.SaveWarningAsync();
        await Task.Delay(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
        Assert.Equal(1, await publisher.OutboxCountAsync());

        // The publisher was never restarted: it must reconnect by itself.
        await infrastructure.StartRabbitMqAsync();
        await consumer.StartAsync();

        await consumer.WaitForWarningsAsync(inQueue, inOutbox);
        await publisher.WaitForEmptyOutboxAsync();
    }

    [Fact]
    public async Task Running_consumer_reconnects_after_a_broker_restart()
    {
        await using var consumer = await TestService.CreateAsync(infrastructure, consumes: true);
        await using var publisher = await TestService.CreateAsync(infrastructure, consumes: false);

        await infrastructure.StopRabbitMqAsync();
        await infrastructure.StartRabbitMqAsync();
        var warningId = await publisher.SaveWarningAsync();

        await consumer.WaitForWarningsAsync(warningId);
    }
}
