using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace SpaceWeather.Messaging;

public static class MessagingServiceExtensions
{
    /// <summary>
    /// Adds the RabbitMQ connection and the worker that sends the outbox.
    /// The service's DbContext must call AddMessagingTables.
    /// </summary>
    public static IServiceCollection AddMessaging<TDbContext>(
        this IServiceCollection services, IConfiguration configuration)
        where TDbContext : DbContext
    {
        services.AddOptions<MessagingOptions>()
            .Bind(configuration)
            .Validate(
                options => options.IsValid(),
                "RabbitMQ settings are not valid: Host, User and Password are required, and times and attempts must be positive.")
            .ValidateOnStart();

        // Lets this library use the service's database without knowing its type.
        services.AddScoped<DbContext>(provider => provider.GetRequiredService<TDbContext>());
        services.AddSingleton<RabbitMqConnection>();
        services.AddSingleton<RabbitMqPublisher>();
        services.AddHostedService<OutboxPublisher>();
        return services;
    }

    /// <summary>Adds the worker that reads the service's queue, and the dead-letter replay.</summary>
    public static IServiceCollection AddMessageConsumer(
        this IServiceCollection services, string queue, Action<MessageHandlers> configure)
    {
        var handlers = new MessageHandlers();
        configure(handlers);

        services.AddSingleton(handlers);
        services.AddSingleton(new ServiceQueues(queue));
        services.AddHostedService<RabbitMqConsumer>();
        services.AddSingleton(provider => new DeadLetterReplayer(
            provider.GetRequiredService<ServiceQueues>(),
            provider.GetRequiredService<RabbitMqConnection>(),
            provider.GetRequiredService<RabbitMqPublisher>(),
            provider.GetRequiredService<ILogger<DeadLetterReplayer>>()));
        return services;
    }
}
