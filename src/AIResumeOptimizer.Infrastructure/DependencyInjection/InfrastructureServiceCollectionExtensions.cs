using AIResumeOptimizer.Application.Abstractions;
using AIResumeOptimizer.Application.Orchestration;
using AIResumeOptimizer.Infrastructure.Caching;
using AIResumeOptimizer.Infrastructure.Configuration;
using AIResumeOptimizer.Infrastructure.Persistence;
using AIResumeOptimizer.Infrastructure.Pipelines;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.KernelMemory;
using Microsoft.KernelMemory.AI.Ollama;

namespace AIResumeOptimizer.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddResumeOptimizerInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment hostEnvironment)
    {
        services.Configure<OllamaOpenAiOptions>(configuration.GetSection(OllamaOpenAiOptions.SectionName));
        services.Configure<DataPersistenceOptions>(configuration.GetSection(DataPersistenceOptions.SectionName));

        var persistence = configuration.GetSection(DataPersistenceOptions.SectionName).Get<DataPersistenceOptions>()
                          ?? new DataPersistenceOptions();

        // Use in-memory DB for local development and automated tests so that
        // neither requires a live Postgres instance. Production (any other env) uses Npgsql.
        if (hostEnvironment.IsEnvironment("Testing") || hostEnvironment.IsDevelopment())
        {
            services.AddDbContext<OptimizationDbContext>(o =>
                o.UseInMemoryDatabase("resume-optimizer-dev"));
        }
        else
        {
            services.AddDbContext<OptimizationDbContext>(o =>
                o.UseNpgsql(persistence.PostgresConnectionString));
        }

        if (!string.IsNullOrWhiteSpace(persistence.RedisConnectionString))
        {
            services.AddStackExchangeRedisCache(r => r.Configuration = persistence.RedisConnectionString);
        }
        else
        {
            services.AddDistributedMemoryCache();
        }

        services.AddScoped<IOptimizationResultCache, DistributedOptimizationResultCache>();
        services.AddScoped<IOptimizationRunRepository, EfOptimizationRunRepository>();
        services.AddScoped<ResumeOptimizationCoordinator>();

        services.AddSingleton<IKernelMemory>(sp =>
        {
            var o = sp.GetRequiredService<IOptions<OllamaOpenAiOptions>>().Value;
            var endpoint = StripOllamaBase(o.Endpoint);
            var cfg = new OllamaConfig
            {
                Endpoint = endpoint,
                TextModel = new OllamaModelConfig(o.ChatModel) { MaxTokenTotal = 131072 },
                EmbeddingModel = new OllamaModelConfig(o.EmbeddingModel) { MaxTokenTotal = 131072 }
            };

            return new KernelMemoryBuilder()
                .WithOllamaTextGeneration(cfg)
                .WithOllamaTextEmbeddingGeneration(cfg)
                .WithSearchClientConfig(new SearchClientConfig { MaxAskPromptSize = 131072, MaxMatchesCount = 20, AnswerTokens = 118192 })
                .WithSimpleVectorDb()
                .WithSimpleFileStorage()
                .Build<MemoryServerless>();
        });

        services.AddSingleton<IResumeOptimizationPipeline, SemanticKernelResumePipeline>();
        services.AddSingleton<IResumeOptimizationPipeline, ExtensionsAiResumePipeline>();
        services.AddSingleton<IResumeOptimizationPipeline, AutoGenResumePipeline>();
        services.AddSingleton<IResumeOptimizationPipeline, KernelMemoryResumePipeline>();
        services.AddSingleton<IOptimizationPipelineResolver, OptimizationPipelineResolver>();

        return services;
    }

    private static string StripOllamaBase(string endpoint)
    {
        var t = endpoint.TrimEnd('/');
        return t.EndsWith("/v1", StringComparison.OrdinalIgnoreCase) ? t[..^3] : t;
    }
}
