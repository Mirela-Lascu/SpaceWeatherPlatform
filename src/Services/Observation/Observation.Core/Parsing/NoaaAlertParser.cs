using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Observation.Core.Parsing;

/// <summary>Reads alerts.json. The end of a warning is only in its text, so it is taken from there.</summary>
public static partial class NoaaAlertParser
{
    private const string IssueTimeFormat = "yyyy-MM-dd HH:mm:ss.FFF";
    private const string TextTimeFormat = "yyyy MMM dd HHmm";

    public static IReadOnlyList<NoaaAlert> Parse(ReadOnlySpan<byte> json) =>
        NoaaJson.ReadList<AlertRecord>(json)
            .Select(record => new NoaaAlert(
                record.ProductId,
                NoaaJson.ReadUtcTime(record.IssueTime, IssueTimeFormat),
                FindValidUntil(record.Message),
                record.Message))
            .ToList();

    private static DateTimeOffset? FindValidUntil(string message)
    {
        var match = ValidUntilLine().Match(message);
        return match.Success ? NoaaJson.ReadUtcTime(match.Groups["time"].Value, TextTimeFormat) : null;
    }

    // A new warning says "Valid To", an extended one "Now Valid Until".
    [GeneratedRegex(@"^(Valid To|Now Valid Until): (?<time>\d{4} [A-Z][a-z]{2} \d{2} \d{4}) UTC", RegexOptions.Multiline)]
    private static partial Regex ValidUntilLine();

    private sealed record AlertRecord(
        [property: JsonPropertyName("product_id")] string ProductId,
        [property: JsonPropertyName("issue_datetime")] string IssueTime,
        [property: JsonPropertyName("message")] string Message);
}
