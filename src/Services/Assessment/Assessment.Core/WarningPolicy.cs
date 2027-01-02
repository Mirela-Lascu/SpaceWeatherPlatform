namespace Assessment.Core;

/// <summary>
/// Decides which findings become warnings. The rules find the same storm again at every check, and
/// people must not receive the same message each time.
/// </summary>
public static class WarningPolicy
{
    /// <summary>
    /// Real warnings and drills are two separate tracks: a finding is compared only with earlier warnings
    /// of its own track. Otherwise a G5 drill would silence a real G2 storm.
    /// </summary>
    public static IReadOnlyList<StormWarning> Decide(
        IEnumerable<StormFinding> findings, IEnumerable<StormWarning> earlier, bool isDrill, DateTimeOffset now)
    {
        var active = earlier.Where(warning => warning.IsDrill == isDrill && warning.ValidUntil > now).ToList();
        var issued = new List<StormWarning>();

        // The most urgent first, so that "storm now" also covers "storm likely" from the same check.
        foreach (var finding in findings
            .Where(finding => finding.ValidUntil > now)
            .OrderByDescending(finding => finding.Kind)
            .ThenByDescending(finding => finding.Level))
        {
            if (active.Any(warning => Covers(warning, finding)))
            {
                continue;
            }

            var warning = new StormWarning(
                Guid.CreateVersion7(now), finding.Kind, finding.Level, finding.Reason, now, finding.ValidUntil, isDrill);
            active.Add(warning);
            issued.Add(warning);
        }

        return issued;
    }

    /// <summary>People already know: they were told about a storm at least this strong and this urgent.</summary>
    private static bool Covers(StormWarning warning, StormFinding finding) =>
        warning.Level >= finding.Level && warning.Kind >= finding.Kind;
}
