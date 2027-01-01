namespace SpaceWeather.Contracts.Events;

/// <summary>Someone asked for warnings by email and must confirm the address.</summary>
public sealed record SubscriptionRequested(
    Guid SubscriberId,
    string Email,
    string ConfirmationCode,
    DateTimeOffset ExpiresAt) : IEvent
{
    public static string Type => "subscription.requested";

    public static int Version => 1;

    // A record prints all its fields by default. This keeps personal data out of the logs.
    public override string ToString() => $"{nameof(SubscriptionRequested)} {{ SubscriberId = {SubscriberId} }}";
}
