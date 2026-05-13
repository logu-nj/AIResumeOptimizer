using AIResumeOptimizer.Application.Abstractions;
using AIResumeOptimizer.Application.Prompting;
using AIResumeOptimizer.Application.Serialization;
using AIResumeOptimizer.Domain;
using AIResumeOptimizer.Infrastructure.Configuration;
using AIResumeOptimizer.Infrastructure.SemanticKernelPlugins;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.OpenAI;

namespace AIResumeOptimizer.Infrastructure.Pipelines;

/// <summary>
/// Semantic Kernel path: prompt-first orchestration with optional native functions as plugins.
/// Execution model: sequential <see cref="Kernel"/> invocations; each call is a discrete LLM round-trip.
/// </summary>
public sealed class SemanticKernelResumePipeline(
    IOptions<OllamaOpenAiOptions> options,
    ILoggerFactory loggerFactory,
    ILogger<SemanticKernelResumePipeline> logger) : IResumeOptimizationPipeline
{
    private readonly OllamaOpenAiOptions _opt = options.Value;

    public OptimizationFramework Framework => OptimizationFramework.SemanticKernel;

    public async Task<ResumeOptimizationResult> ExecuteAsync(ResumeOptimizationRequest request, CancellationToken cancellationToken)
    {
        var correlationId = request.CorrelationId ?? throw new InvalidOperationException("CorrelationId is required.");

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linked.CancelAfter(TimeSpan.FromSeconds(_opt.RequestTimeoutSeconds));

        var kernel = BuildKernel();

        var settings = new OpenAIPromptExecutionSettings
        {
            MaxTokens = 4096,
            Temperature = 0.25
        };

        var steps = new List<string>();
        var roundTrips = 0;

        async Task<string> RunPromptAsync(string stepName, string prompt)
        {
            steps.Add(stepName);
            roundTrips++;
            logger.LogInformation("SK step {Step} correlation {CorrelationId}", stepName, correlationId);
            var result = await kernel
                .InvokePromptAsync(prompt, new KernelArguments(settings), cancellationToken: linked.Token)
                .ConfigureAwait(false);
            return result.GetValue<string>() ?? result.ToString();
        }

        var p1 = await RunPromptAsync("parse-ats", ResumePromptLibrary.StageParseAndAts(request.ResumeText, request.JobDescriptionText)).ConfigureAwait(false);
        var dto1 = ModelJsonExtractor.DeserializeRequired<ParseAndAtsDto>(ModelJsonExtractor.ExtractJsonObject(p1));

        var p2 = await RunPromptAsync("skills", ResumePromptLibrary.StageSkillsAndSuggestions(request.ResumeText, request.JobDescriptionText)).ConfigureAwait(false);
        var dto2 = ModelJsonExtractor.DeserializeRequired<SkillsAndSuggestionsDto>(ModelJsonExtractor.ExtractJsonObject(p2));

        var prior = ModelJsonExtractor.ExtractJsonObject(p1) + "\n" + ModelJsonExtractor.ExtractJsonObject(p2);
        var p3 = await RunPromptAsync("final", ResumePromptLibrary.StageFinal(request.ResumeText, request.JobDescriptionText, prior)).ConfigureAwait(false);
        var dto3 = ModelJsonExtractor.DeserializeRequired<FinalNarrativeDto>(ModelJsonExtractor.ExtractJsonObject(p3));

        string pluginDigest;
        try
        {
            var fn = kernel.Plugins["ResumeSignals"]["EstimateMetrics"];
            var fnResult = await kernel
                .InvokeAsync(fn, new KernelArguments { ["text"] = request.ResumeText }, cancellationToken: linked.Token)
                .ConfigureAwait(false);
            pluginDigest = fnResult.GetValue<string>() ?? fnResult.ToString();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "SK plugin invocation failed (tool failure demonstration path)");
            pluginDigest = $"plugin_error:{ex.Message}";
        }

        var approxTokens = ApproxTokens(p1 + p2 + p3);
        return new ResumeOptimizationResult(
            correlationId,
            OptimizationFramework.SemanticKernel,
            new ParsedResume(dto1.Headline, dto1.Sections, dto1.Skills, dto1.NormalizedPlainText),
            new AtsAnalysisResult(dto1.AtsStrengths, dto1.AtsRisks, dto1.EstimatedAtsScore, dto1.AtsRationale),
            new SkillMatchingResult(dto2.MatchedSkills, dto2.TransferableSkills, dto2.Gaps),
            dto2.MissingKeywords,
            dto2.ImprovementSuggestions,
            dto3.ClarificationQuestions,
            dto3.FinalOptimizedSummary,
            dto3.MemoryContextDigest,
            new WorkflowDiagnostics(
                steps,
                approxTokens,
                roundTrips,
                UsedToolCalling: true,
                UsedStreaming: false,
                UsedVectorMemory: false,
                LastErrorCode: null,
                Extra: new Dictionary<string, string> { ["resumeMetrics"] = pluginDigest }));

    }

    private Kernel BuildKernel()
    {
        var kb = Kernel.CreateBuilder();
        kb.Services.AddSingleton(loggerFactory);
        kb.AddOpenAIChatCompletion(_opt.ChatModel, new Uri(_opt.Endpoint.TrimEnd('/')), _opt.ApiKey, orgId: null);
        kb.Plugins.AddFromType<ResumeSignalPlugin>("ResumeSignals");
        return kb.Build();
    }

    private static int ApproxTokens(string text) => Math.Max(1, text.Length / 4);
}
