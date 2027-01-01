using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using SpaceWeather.Messaging;

namespace Integration.Tests.Messaging;

/// <summary>Checks the promises of the messaging library with a real database and a real broker.</summary>
public class MessagingTests(Infrastructure infrastructure) : IClassFixture<Infrastructure>
{
    [Fact]
    public async Task Event_travels_from_the_outbox_of_one_service_to_the_handler_of_another()
    {
        await using var consumer = await TestService.CreateAsync(infrastructure, consumes: true);
        await using var publisher = await TestService.CreateAsync(infrastructure, consumes: false);

        var warningId = await publisher.SaveWarningAsync();

        await consumer.WaitForWarningsAsync(warningId);
        await publisher.WaitForEmptyOutboxAsync();
    }

    [Fact]
    public async Task Event_is_not_sent_when_the_transaction_is_undone()
    {
        await using var consumer = await TestService.CreateAsync(infrastructure, consumes: true);
        await using var publisher = await TestService.CreateAsync(infrastructure, consumes: false);

        await using (var database = publisher.OpenDatabase())
        {
            await using var transaction = await database.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);
            database.AddToOutbox(TestService.NewWarning(), DateTimeOffset.UtcNow);
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);
            await transaction.RollbackAsync(TestContext.Current.CancellationToken);
        }

        // The second event is sent after the first would have been, so waiting for it is enough.
        var savedId = await publisher.SaveWarningAsync();
        await consumer.WaitForWarningsAsync(savedId);
    }

    [Fact]
    public async Task Event_waits_in_the_outbox_until_some_service_wants_it()
    {
        await using var publisher = await TestService.CreateAsync(infrastructure, consumes: false);

        var warningId = await publisher.SaveWarningAsync();
        await Task.Delay(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
        Assert.Equal(1, await publisher.OutboxCountAsync());

        await using var consumer = await TestService.CreateAsync(infrastructure, consumes: true);
        await consumer.WaitForWarningsAsync(warningId);
        await publisher.WaitForEmptyOutboxAsync();
    }

    [Fact]
    public async Task Repeated_message_is_processed_once()
    {
        await using var consumer = await TestService.CreateAsync(infrastructure, consumes: true);
        var repeated = TestService.NewWarning();
        var last = TestService.NewWarning();
        var message = TestService.NewMessage(repeated);

        await consumer.SendDirectlyAsync(consumer.Queue, message);
        await consumer.SendDirectlyAsync(consumer.Queue, message);
        await consumer.SendDirectlyAsync(consumer.Queue, TestService.NewMessage(last));

        // Messages are processed in order, so when the last one is done the repeat was handled too.
        await consumer.WaitForWarningsAsync(repeated.WarningId, last.WarningId);
        Assert.Equal(2, consumer.Behaviour.Attempts);
    }

    [Fact]
    public async Task Failed_message_is_tried_again_and_leaves_no_partial_data()
    {
        await using var consumer = await TestService.CreateAsync(infrastructure, consumes: true);
        consumer.Behaviour.FailuresBeforeSuccess = TestService.MaxAttempts - 1;
        var warning = TestService.NewWarning();

        await consumer.SendDirectlyAsync(consumer.Queue, TestService.NewMessage(warning));

        // The handler saves a row before it fails. One row in the end means the others were undone.
        await consumer.WaitForWarningsAsync(warning.WarningId);
        Assert.Equal(TestService.MaxAttempts, consumer.Behaviour.Attempts);
        Assert.Equal(0u, await consumer.MessageCountAsync(consumer.DeadLetterQueue));
    }

    [Fact]
    public async Task Dead_letter_is_processed_once_after_a_replay()
    {
        await using var consumer = await TestService.CreateAsync(infrastructure, consumes: true);
        consumer.Behaviour.FailuresBeforeSuccess = HandlerBehaviour.AlwaysFail;
        var warning = TestService.NewWarning();
        var message = TestService.NewMessage(warning);

        await consumer.SendDirectlyAsync(consumer.Queue, message);
        await consumer.WaitForDeadLettersAsync(1);
        Assert.Equal(TestService.MaxAttempts, consumer.Behaviour.Attempts);
        Assert.Empty(await consumer.HandledWarningsAsync());
        Assert.Equal(0, await consumer.ProcessedCountAsync());

        // The cause is fixed. A second copy of the same message must not be processed again.
        consumer.Behaviour.FailuresBeforeSuccess = 0;
        await consumer.SendDirectlyAsync(consumer.DeadLetterQueue, message);
        Assert.Equal(2, await consumer.ReplayDeadLettersAsync());

        var last = TestService.NewWarning();
        await consumer.SendDirectlyAsync(consumer.Queue, TestService.NewMessage(last));
        await consumer.WaitForWarningsAsync(warning.WarningId, last.WarningId);
        Assert.Equal(0u, await consumer.MessageCountAsync(consumer.DeadLetterQueue));
        Assert.Equal(0, await consumer.ReplayDeadLettersAsync());
    }

    [Fact]
    public async Task Replayed_message_that_still_fails_gets_new_attempts_and_returns_to_dead_letters()
    {
        await using var consumer = await TestService.CreateAsync(infrastructure, consumes: true);
        consumer.Behaviour.FailuresBeforeSuccess = HandlerBehaviour.AlwaysFail;
        await consumer.SendDirectlyAsync(consumer.Queue, TestService.NewMessage(TestService.NewWarning()));
        await consumer.WaitForDeadLettersAsync(1);

        Assert.Equal(1, await consumer.ReplayDeadLettersAsync());

        await Eventually.BecomesTrueAsync(
            () => Task.FromResult(consumer.Behaviour.Attempts == 2 * TestService.MaxAttempts), "all new attempts are used");
        await consumer.WaitForDeadLettersAsync(1);
    }

    [Theory]
    [InlineData("this is not JSON")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"messageId":"0199a1f0-7d2f-7c63-8e1f-4a7a1dab2c22","type":"unknown.event","version":1,"occurredAt":"2027-01-02T18:05:04Z","data":{}}""")]
    [InlineData("""{"messageId":"0199a1f0-7d2f-7c63-8e1f-4a7a1dab2c22","type":"warning.issued","version":1,"occurredAt":"2027-01-02T18:05:04Z","data":{}}""")]
    public async Task Unreadable_message_goes_to_dead_letters_and_does_not_block_others(string body)
    {
        await using var consumer = await TestService.CreateAsync(infrastructure, consumes: true);
        var good = TestService.NewWarning();

        await consumer.SendDirectlyAsync(consumer.Queue, body);
        await consumer.SendDirectlyAsync(consumer.Queue, TestService.NewMessage(good));

        await consumer.WaitForWarningsAsync(good.WarningId);
        await consumer.WaitForDeadLettersAsync(1);
        Assert.Equal(1, consumer.Behaviour.Attempts);
    }

    [Fact]
    public async Task Missing_rabbitmq_settings_stop_the_startup()
    {
        var builder = Host.CreateEmptyApplicationBuilder(null);
        builder.Services.AddDbContext<TestDbContext>();
        builder.Services.AddMessaging<TestDbContext>(new ConfigurationBuilder().Build());
        var host = builder.Build();
        await using var _ = (IAsyncDisposable)host;

        var error = await Assert.ThrowsAsync<OptionsValidationException>(
            () => host.StartAsync(TestContext.Current.CancellationToken));

        Assert.Contains("Host, User and Password are required", error.Message);
    }

    [Fact]
    public void Default_retry_settings_match_the_contract()
    {
        var options = new MessagingOptions();

        Assert.Equal(TimeSpan.FromSeconds(30), options.RetryDelay);
        Assert.Equal(40, options.MaxAttempts);
    }
}
