namespace Assessment.Core.Prediction;

/// <summary>
/// Says which Kp is expected in the coming periods. The rest of the service does not know where the
/// numbers come from, so a time-series model can replace NOAA's forecast later. It is asynchronous because
/// such a model would be called over the network.
/// </summary>
public interface IStormPredictor
{
    Task<IReadOnlyList<KpPrediction>> PredictAsync(
        SpaceWeatherData data, DateTimeOffset now, CancellationToken cancellationToken);
}
