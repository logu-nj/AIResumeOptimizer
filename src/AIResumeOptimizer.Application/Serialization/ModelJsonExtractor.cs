using System.Text.Json;

namespace AIResumeOptimizer.Application.Serialization;

/// <summary>
/// Production pattern: never trust model JSON. Extract, validate, optionally repair, then deserialize.
/// </summary>
public static class ModelJsonExtractor
{
    /// <summary>
    /// Attempts to extract the first balanced JSON object from raw LLM output.
    /// Handles markdown code fences (```json ... ```) produced by many local models.
    /// Returns <c>null</c> if no complete, balanced JSON object is found.
    /// </summary>
    public static string? TryExtractJsonObject(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        // ── Step 1: strip markdown code fences ──────────────────────────────
        // Gemma/Ollama models frequently wrap JSON in ```json ... ``` blocks.
        // We peel the fence off before scanning so the brace search is clean.
        var content = raw.AsSpan().Trim();
        if (content.StartsWith("```json", StringComparison.OrdinalIgnoreCase))
            content = content["```json".Length..].TrimStart();
        else if (content.StartsWith("```"))
            content = content[3..].TrimStart();

        if (content.EndsWith("```"))
            content = content[..^3].TrimEnd();

        // ── Step 2: find the opening brace ──────────────────────────────────
        var str = content.ToString();
        var openIdx = str.IndexOf('{');
        if (openIdx < 0)
            return null;

        // ── Step 3: balanced-brace scan ─────────────────────────────────────
        // Walk forward from the first '{', tracking depth.
        // This correctly handles nested objects and detects truncated output
        // (depth never returns to 0 → the JSON is incomplete → return null).
        var depth = 0;
        var inString = false;
        var escape = false;
        for (var i = openIdx; i < str.Length; i++)
        {
            var c = str[i];
            if (escape)           { escape = false; continue; }
            if (c == '\\' && inString) { escape = true; continue; }
            if (c == '"')         { inString = !inString; continue; }
            if (inString)         continue;

            if (c == '{')  depth++;
            else if (c == '}')
            {
                depth--;
                if (depth == 0)
                    return str[openIdx..(i + 1)];  // complete, balanced object
            }
        }

        // Depth never reached 0 — the model output was truncated before the closing brace.
        return null;
    }

    /// <summary>
    /// Extracts the first JSON object from raw LLM output.
    /// Throws <see cref="InvalidOperationException"/> when the output is empty or contains no JSON object,
    /// providing a clear, recoverable error for the pipeline error-handling path.
    /// </summary>
    public static string ExtractJsonObject(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            throw new InvalidOperationException("Model returned an empty response.");

        return TryExtractJsonObject(raw)
            ?? throw new InvalidOperationException(
                $"Model output did not contain a JSON object (first 200 chars): {raw[..Math.Min(raw.Length, 200)]}");
    }

    public static T DeserializeRequired<T>(string json, JsonSerializerOptions? options = null)
    {
        options ??= new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        return JsonSerializer.Deserialize<T>(json, options)
               ?? throw new InvalidOperationException("Deserialization returned null.");
    }
}
