namespace AIResumeOptimizer.Infrastructure.Configuration;

public sealed class OllamaOpenAiOptions
{
    public const string SectionName = "OpenAiCompatible";

    /// <summary>OpenAI-compatible base URL, for example http://ollama:11434/v1</summary>
    public string Endpoint { get; set; } = "http://localhost:11434/v1";

    public string ApiKey { get; set; } = "ollama";

    public string ChatModel { get; set; } = "llama3.2";

    public string EmbeddingModel { get; set; } = "nomic-embed-text";

    public int RequestTimeoutSeconds { get; set; } = 180;

    public int MaxAgentRounds { get; set; } = 12;
}

public sealed class DataPersistenceOptions
{
    public const string SectionName = "Persistence";

    public string PostgresConnectionString { get; set; } =
        "Host=localhost;Port=5432;Database=resumeoptimizer;Username=postgres;Password=postgres";

    public string? RedisConnectionString { get; set; }
}
