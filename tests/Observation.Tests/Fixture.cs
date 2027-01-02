namespace Observation.Tests;

/// <summary>Reads the trimmed copies of real NOAA files.</summary>
internal static class Fixture
{
    public static byte[] Read(string name) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    public static DateTimeOffset Utc(string time) => DateTimeOffset.Parse(time + "Z", null);
}
