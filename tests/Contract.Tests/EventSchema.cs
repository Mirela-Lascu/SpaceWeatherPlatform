using System.Text.Json.Nodes;
using Json.Schema;

namespace Contract.Tests;

/// <summary>One file from contracts/events/, used to check messages.</summary>
public sealed class EventSchema
{
    private const string Extension = ".schema.json";
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "events");
    private static readonly EvaluationOptions Options = CreateOptions();

    private readonly JsonSchema _schema;

    private EventSchema(string routingKey)
    {
        var text = File.ReadAllText(Path.Combine(Folder, routingKey + Extension));
        _schema = JsonSchema.FromText(text);
        Json = JsonNode.Parse(text)!;
    }

    /// <summary>The schema itself, to read its fields and examples.</summary>
    public JsonNode Json { get; }

    public JsonNode Example => Json["examples"]!.AsArray().Single()!;

    /// <summary>The routing keys of all event schemas. The files are named after them.</summary>
    public static IEnumerable<string> RoutingKeys =>
        Directory.GetFiles(Folder, "*" + Extension)
            .Select(path => Path.GetFileName(path)[..^Extension.Length])
            .Where(name => name != "envelope");

    public static EventSchema Load(string routingKey) => new(routingKey);

    public bool Accepts(JsonNode? message) => _schema.Evaluate(message, Options).IsValid;

    private static EvaluationOptions CreateOptions()
    {
        // Without this option "format" (uuid, email, date-time) is only a comment.
        var options = new EvaluationOptions { RequireFormatValidation = true };
        options.SchemaRegistry.Register(JsonSchema.FromFile(Path.Combine(Folder, "envelope" + Extension)));
        return options;
    }
}
