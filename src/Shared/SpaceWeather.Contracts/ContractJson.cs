using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpaceWeather.Contracts;

/// <summary>The JSON rules from contracts/README.md: camelCase, UTC times ending in Z, lists of values as text.</summary>
public static class ContractJson
{
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    /// <summary>Applies the rules to other options, such as those of the REST controllers.</summary>
    public static void Configure(JsonSerializerOptions options)
    {
        // A missing or null required field is an error, not a silent default value.
        options.RespectRequiredConstructorParameters = true;
        options.RespectNullableAnnotations = true;
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        options.Converters.Add(new UtcTimeConverter());
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Configure(options);
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}
