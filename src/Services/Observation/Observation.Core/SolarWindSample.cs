namespace Observation.Core;

/// <summary>
/// The solar wind in one minute: magnetic field in nT (Bz in GSM coordinates), speed in km/s and
/// density in protons per cubic centimetre.
/// </summary>
public sealed record SolarWindSample(DateTimeOffset Time, double Bz, double Bt, double Speed, double? Density);
