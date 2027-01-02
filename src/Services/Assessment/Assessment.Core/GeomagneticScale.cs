namespace Assessment.Core;

/// <summary>NOAA geomagnetic storm scale, from minor to extreme.</summary>
public enum StormLevel
{
    G1 = 1,
    G2 = 2,
    G3 = 3,
    G4 = 4,
    G5 = 5,
}

/// <summary>
/// Converts a Kp value to a storm level. Kp comes in thirds, and "Kp 5" means the three values
/// 4.67, 5.00 and 5.33, so each level starts a third below the whole number. Only G5 is different:
/// NOAA counts 8.67 as G4.
/// </summary>
public static class GeomagneticScale
{
    public const double StormKp = 4.67;
    public const double MaxKp = 9;

    /// <summary>Returns null if the value is below storm level.</summary>
    public static StormLevel? LevelOf(double kp) => kp switch
    {
        >= 9 => StormLevel.G5,
        >= 7.67 => StormLevel.G4,
        >= 6.67 => StormLevel.G3,
        >= 5.67 => StormLevel.G2,
        >= StormKp => StormLevel.G1,
        _ => null,
    };
}
