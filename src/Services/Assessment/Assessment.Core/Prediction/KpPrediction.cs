namespace Assessment.Core.Prediction;

/// <summary>The Kp expected in a 3-hour period.</summary>
public sealed record KpPrediction(DateTimeOffset Start, double Kp)
{
    public DateTimeOffset End => Start + KpValue.PeriodLength;
}
