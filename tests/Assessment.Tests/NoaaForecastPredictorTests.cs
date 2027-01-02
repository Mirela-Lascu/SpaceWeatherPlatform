using Assessment.Core;
using Assessment.Core.Prediction;

namespace Assessment.Tests;

public class NoaaForecastPredictorTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 2, 19, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset CurrentPeriod = Now.AddHours(-1);

    [Fact]
    public async Task Returns_the_future_periods_in_order()
    {
        var predictions = await PredictAsync(
            new KpValue(CurrentPeriod.AddHours(6), 5.67, KpStatus.Predicted),
            new KpValue(CurrentPeriod.AddHours(-3), 9, KpStatus.Observed),
            new KpValue(CurrentPeriod, 8, KpStatus.Estimated),
            new KpValue(CurrentPeriod.AddHours(3), 5.33, KpStatus.Estimated)); // Estimated, but not started yet.

        Assert.Equal(
            [new(CurrentPeriod.AddHours(3), 5.33), new(CurrentPeriod.AddHours(6), 5.67)],
            predictions);
    }

    [Fact]
    public async Task Period_that_just_started_counts_until_noaa_estimates_it() =>
        Assert.Single(await PredictAsync(new KpValue(CurrentPeriod, 5, KpStatus.Predicted)));

    [Fact]
    public async Task Prediction_for_a_period_that_ended_does_not_count() =>
        Assert.Empty(await PredictAsync(new KpValue(CurrentPeriod.AddHours(-3), 5, KpStatus.Predicted)));

    private static Task<IReadOnlyList<KpPrediction>> PredictAsync(params KpValue[] values) =>
        new NoaaForecastPredictor().PredictAsync(new(values, [], []), Now, TestContext.Current.CancellationToken);
}
