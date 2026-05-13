using System.Text.Json;

namespace AIResumeOptimizer.Application.Serialization;

/// <summary>
/// Production pattern: never trust model JSON. Extract, validate, optionally repair, then deserialize.
/// </summary>
public static class ModelJsonExtractor
{
    public static string ExtractJsonObject(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            throw new InvalidOperationException("Empty model output.");

        var start = raw.IndexOf('{');
        var end = raw.LastIndexOf('}');
        if (start < 0 || end <= start)
            throw new InvalidOperationException("Model output did not contain a JSON object.");

        return raw[start..(end + 1)];
    }

    public static T DeserializeRequired<T>(string json, JsonSerializerOptions? options = null)
    {
        options ??= new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        return JsonSerializer.Deserialize<T>(json, options)
               ?? throw new InvalidOperationException("Deserialization returned null.");
    }
}
