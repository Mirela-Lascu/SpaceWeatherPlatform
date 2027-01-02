using System.Globalization;

namespace Assessment.Core.Rules;

/// <summary>
/// Warning, "storm possible within the hour": the solar wind is fast and its magnetic field points south.
/// A southward field (negative Bz) connects with the Earth's field and lets the energy in. The satellites are
/// 1.5 million km away, so the wind they measure needs about an hour to arrive.
/// </summary>
public sealed class SolarWindRule(SolarWindLimits limits) : IStormRule
{
    // The travel time of the wind from the satellites to the Earth.
    private static readonly TimeSpan Validity = TimeSpan.FromHours(1);

    public StormFinding? Evaluate(RuleInput input)
    {
        if (input.Data.SolarWind.Count == 0)
        {
            return null;
        }

        // The window ends at the newest sample, not now, so old data gives an old warning that is already expired.
        var newest = input.Data.SolarWind.Max(sample => sample.Time);
        var validUntil = newest + Validity;
        var window = input.Data.SolarWind.Where(sample => sample.Time > newest - limits.Window).ToList();
        if (validUntil <= input.Now || window.Count < limits.MinSamples)
        {
            return null;
        }

        var bz = window.Average(sample => sample.Bz);
        var speed = window.Average(sample => sample.Speed);
        if (bz > limits.MaxBz || speed < limits.MinSpeed)
        {
            return null;
        }

        // The wind says that a storm is possible, not how strong it will be, so the level is the lowest one.
        return new StormFinding(
            WarningKind.Warning,
            StormLevel.G1,
            string.Create(
                CultureInfo.InvariantCulture,
                $"Solar wind: average Bz {bz:0.0} nT and speed {speed:0} km/s over {limits.Window.TotalMinutes:0} minutes"),
            validUntil);
    }
}

/// <summary>
/// The limits of the solar wind rule. Together, 10 nT and 500 km/s give an electric field of 5 mV/m, the
/// value that Gonzalez and Tsurutani (1987) found before intense storms.
/// </summary>
public sealed class SolarWindLimits
{
    /// <summary>The average Bz must be this low or lower, in nT.</summary>
    public double MaxBz { get; set; } = -10;

    /// <summary>The average speed must be this high or higher, in km/s.</summary>
    public double MinSpeed { get; set; } = 500;

    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>With fewer measured minutes than this, the average says too little.</summary>
    public int MinSamples { get; set; } = 10;

    public bool IsValid() =>
        MaxBz < 0 && MinSpeed > 0 && MinSamples > 0 && MinSamples <= Window.TotalMinutes;
}
