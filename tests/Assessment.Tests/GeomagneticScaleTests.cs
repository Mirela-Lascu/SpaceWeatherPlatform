using Assessment.Core;

namespace Assessment.Tests;

public class GeomagneticScaleTests
{
    // Kp comes in thirds, so the two values around each limit are 0.33 or 0.34 apart.
    [Theory]
    [InlineData(0, null)]
    [InlineData(4.33, null)]
    [InlineData(4.67, StormLevel.G1)]
    [InlineData(5.33, StormLevel.G1)]
    [InlineData(5.67, StormLevel.G2)]
    [InlineData(6.33, StormLevel.G2)]
    [InlineData(6.67, StormLevel.G3)]
    [InlineData(7.33, StormLevel.G3)]
    [InlineData(7.67, StormLevel.G4)]
    [InlineData(8.67, StormLevel.G4)]
    [InlineData(9, StormLevel.G5)]
    public void Each_level_starts_at_its_limit(double kp, StormLevel? expected) =>
        Assert.Equal(expected, GeomagneticScale.LevelOf(kp));
}
