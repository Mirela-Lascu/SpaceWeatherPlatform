using System.Globalization;

namespace Assessment.Core;

/// <summary>
/// Issues a warning for a simulated storm. It uses the same policy and the same path as a real one, but
/// its own track, and it saves no assessment, so the current storm level does not change.
/// </summary>
public sealed class DrillService(IAssessmentRepository repository, TimeProvider clock)
{
    /// <summary>Returns null if a drill of the same or a higher level is still valid.</summary>
    public async Task<StormWarning?> StartAsync(double kp, TimeSpan validity, CancellationToken cancellationToken)
    {
        var level = GeomagneticScale.LevelOf(kp)
            ?? throw new ArgumentOutOfRangeException(nameof(kp), kp, "A drill needs a Kp at storm level.");
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(validity, TimeSpan.Zero);

        var now = clock.GetUtcNow();
        var finding = new StormFinding(
            WarningKind.Alert, level, "Simulated Kp " + kp.ToString("0.00", CultureInfo.InvariantCulture), now + validity);
        var issued = await repository.IssueWarningsAsync(
            earlier => WarningPolicy.Decide([finding], earlier, isDrill: true, now), now, cancellationToken);
        return issued.SingleOrDefault();
    }
}
