namespace Assessment.Core.Prediction;

/// <summary>Uses NOAA's own forecast, which is already part of the data.</summary>
public sealed class NoaaForecastPredictor : IStormPredictor
{
    public Task<IReadOnlyList<KpPrediction>> PredictAsync(
        SpaceWeatherData data, DateTimeOffset now, CancellationToken cancellationToken)
    {
        // NOAA also marks periods that have not started as "estimated". They are still the future.
        var predictions = data.Kp
            .Where(value => value.Start > now || (value.Status == KpStatus.Predicted && value.End > now))
            .OrderBy(value => value.Start)
            .Select(value => new KpPrediction(value.Start, value.Kp))
            .ToList();
        return Task.FromResult<IReadOnlyList<KpPrediction>>(predictions);
    }
}
