using System.Globalization;
using System.Text.Json.Nodes;
using Json.Schema;
using YamlDotNet.Serialization;

namespace Contract.Tests;

/// <summary>One file from contracts/openapi/, used to check the responses of a service.</summary>
public sealed class OpenApiDocument
{
    private static readonly EvaluationOptions Options = new() { RequireFormatValidation = true };

    private readonly JsonNode _json;

    private OpenApiDocument(JsonNode json) => _json = json;

    /// <summary>The documented operations, for example "GET /api/observations/kp-index".</summary>
    public IEnumerable<string> Operations =>
        from path in _json["paths"]!.AsObject()
        from method in path.Value!.AsObject()
        select $"{method.Key.ToUpperInvariant()} {path.Key}";

    public static OpenApiDocument Load(string service)
    {
        var yaml = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "openapi", service + ".yaml"));
        var content = new DeserializerBuilder().WithAttemptingUnquotedStringTypeDeserialization().Build()
            .Deserialize<object>(yaml);
        return new OpenApiDocument(ToJson(content)!);
    }

    /// <summary>The schema of a JSON response, for example of status 200.</summary>
    public JsonNode ResponseSchema(string path, string method, int status) =>
        Resolve(Resolve(_json["paths"]![path]![method]!["responses"]![status.ToString(CultureInfo.InvariantCulture)]!)
            ["content"]!.AsObject().Single().Value!["schema"]!);

    public JsonNode Schema(string name) => _json["components"]!["schemas"]![name]!;

    public JsonNode Parameter(string name) => _json["components"]!["parameters"]![name]!["schema"]!;

    /// <summary>The fields of the objects in a list response.</summary>
    public IReadOnlyDictionary<string, JsonNode> ItemFields(string path) =>
        Resolve(ResponseSchema(path, "get", 200)["properties"]!["items"]!["items"]!)["properties"]!
            .AsObject().ToDictionary(field => field.Key, field => field.Value!);

    public bool Accepts(JsonNode schema, JsonNode? value)
    {
        // JSON Schema finds shared definitions in "$defs", OpenAPI in "components/schemas".
        var complete = schema.DeepClone().AsObject();
        complete["$defs"] = _json["components"]!["schemas"]!.DeepClone();
        var text = complete.ToJsonString().Replace("#/components/schemas/", "#/$defs/");
        return JsonSchema.FromText(text).Evaluate(value, Options).IsValid;
    }

    private JsonNode Resolve(JsonNode node) =>
        node["$ref"] is { } reference
            ? reference.GetValue<string>().Split('/').Skip(1).Aggregate(_json, (parent, name) => parent[name]!)
            : node;

    private static JsonNode? ToJson(object? value) => value switch
    {
        null => null,
        IDictionary<object, object> map => new JsonObject(
            map.Select(pair => KeyValuePair.Create(Convert.ToString(pair.Key, CultureInfo.InvariantCulture)!, ToJson(pair.Value)))),
        IList<object> list => new JsonArray([.. list.Select(ToJson)]),
        _ => JsonValue.Create(value),
    };
}
