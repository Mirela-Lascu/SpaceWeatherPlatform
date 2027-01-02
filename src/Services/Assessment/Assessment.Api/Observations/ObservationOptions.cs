namespace Assessment.Api.Observations;

/// <summary>Where the Observation service is.</summary>
public sealed class ObservationOptions
{
    public Uri? BaseUrl { get; set; }

    internal bool IsValid() =>
        BaseUrl is { IsAbsoluteUri: true } && (BaseUrl.Scheme == Uri.UriSchemeHttp || BaseUrl.Scheme == Uri.UriSchemeHttps);
}
