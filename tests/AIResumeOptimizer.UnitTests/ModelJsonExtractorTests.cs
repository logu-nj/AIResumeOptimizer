using AIResumeOptimizer.Application.Serialization;

namespace AIResumeOptimizer.UnitTests;

public sealed class ModelJsonExtractorTests
{
    [Fact]
    public void ExtractJsonObject_trims_markdown_fences_and_prefix_noise()
    {
        const string raw = """
            Here you go:
            ```json
            { "a": 1 }
            ```
            """;

        var json = ModelJsonExtractor.ExtractJsonObject(raw);
        Assert.Equal("""{ "a": 1 }""", json);
    }

    [Fact]
    public void DeserializeRequired_throws_on_invalid_json()
    {
        Assert.Throws<System.Text.Json.JsonException>(() =>
            ModelJsonExtractor.DeserializeRequired<TestDto>("not-json"));
    }

    private sealed class TestDto
    {
        public int A { get; set; }
    }
}
