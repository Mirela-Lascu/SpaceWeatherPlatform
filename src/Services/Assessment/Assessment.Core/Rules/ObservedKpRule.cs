namespace Assessment.Core.Rules;

/// <summary>Alert, "storm now": the newest observed or estimated Kp is at storm level.</summary>
public sealed class ObservedKpRule : IStormRule
{
    public StormFinding? Evaluate(RuleInput input)
    {
        var storms =
            from value in input.Data.Kp
            where value.Status != KpStatus.Predicted
            where value.Start <= input.Now // An estimated value can belong to a period that has not started.
            let validUntil = ValidUntil(value)
            where validUntil > input.Now
            let level = GeomagneticScale.LevelOf(value.Kp)
            where level is not null
            orderby value.Kp descending, validUntil descending
            select new StormFinding(
                WarningKind.Alert,
                level.Value,
                $"{value.Status} {ReasonText.Kp(value.Kp)} for {ReasonText.Period(value.Start, value.End)}",
                validUntil);

        return storms.FirstOrDefault();
    }

    /// <summary>
    /// An estimate is valid until its period ends. An observed value is published only after its period
    /// ends, so it stays valid for one more period, until the next one is published.
    /// </summary>
    private static DateTimeOffset ValidUntil(KpValue value) =>
        value.Status == KpStatus.Observed ? value.End + KpValue.PeriodLength : value.End;
}
