using Observation.Core;
using Observation.Core.Parsing;
using static Observation.Tests.Fixture;

namespace Observation.Tests;

public class NoaaAlertParserTests
{
    private static readonly IReadOnlyList<NoaaAlert> Alerts = NoaaAlertParser.Parse(Read("alerts.json"));

    [Fact]
    public void Reads_every_message_with_its_full_text()
    {
        Assert.Equal(["K05W", "A20F", "K05A", "K05W", "K04W"], Alerts.Select(alert => alert.ProductId));
        Assert.StartsWith("Space Weather Message Code: WARK05", Alerts[0].Message);
    }

    [Fact]
    public void Reads_the_issue_time_as_utc_with_milliseconds() =>
        Assert.Equal(Utc("2026-12-30T01:22:07.327"), Alerts[0].IssuedAt);

    [Fact]
    public void Finds_the_end_of_new_and_extended_warnings()
    {
        Assert.Equal(Utc("2026-12-30T06:00:00"), Alerts[0].ValidUntil);
        Assert.Equal(Utc("2026-12-24T23:59:00"), Alerts[3].ValidUntil);
    }

    [Fact]
    public void Watches_alerts_and_cancelled_warnings_have_no_end()
    {
        Assert.Null(Alerts[1].ValidUntil);
        Assert.Null(Alerts[2].ValidUntil);
        Assert.Contains("CANCEL WARNING", Alerts[4].Message);
        Assert.Null(Alerts[4].ValidUntil);
    }
}
