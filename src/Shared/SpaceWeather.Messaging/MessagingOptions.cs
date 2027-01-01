namespace SpaceWeather.Messaging;

/// <summary>Connection to RabbitMQ and the retry settings. The defaults follow contracts/README.md.</summary>
public sealed class MessagingOptions
{
    public string Host { get; set; } = string.Empty;

    public int Port { get; set; } = 5672;

    public string User { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    /// <summary>How long a failed message waits before the next attempt.</summary>
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>After this many failures the message goes to the dead-letter queue.</summary>
    public int MaxAttempts { get; set; } = 40;

    /// <summary>How often the outbox is checked for new events.</summary>
    public TimeSpan OutboxInterval { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>Pause after the broker or the database could not be reached.</summary>
    public TimeSpan ReconnectDelay { get; set; } = TimeSpan.FromSeconds(5);

    internal bool IsValid() =>
        Host.Length > 0 && User.Length > 0 && Password.Length > 0
        && MaxAttempts > 0 && RetryDelay > TimeSpan.Zero
        && OutboxInterval > TimeSpan.Zero && ReconnectDelay > TimeSpan.Zero;
}
