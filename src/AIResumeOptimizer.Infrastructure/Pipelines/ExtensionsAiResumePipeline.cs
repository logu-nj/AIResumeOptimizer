using System.ClientModel;
using AIResumeOptimizer.Application.Abstractions;
using AIResumeOptimizer.Application.Prompting;
using AIResumeOptimizer.Application.Serialization;
using AIResumeOptimizer.Domain;
using AIResumeOptimizer.Infrastructure.Configuration;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenAI;

namespace AIResumeOptimizer.Infrastructure.Pipelines;

/// <summary>
/// Microsoft.Extensions.AI path: unify chat clients behind <see cref="IChatClient"/> for library-agnostic orchestration.
/// In current MEAI versions, OpenAI SDK <see cref="OpenAI.Chat.ChatClient"/> is adapted via <c>AsIChatClient()</c>.
/// </summary>
public sealed class ExtensionsAiResumePipeline : IResumeOptimizationPipeline
{
    private readonly IChatClient _chatClient;
    private readonly OllamaOpenAiOptions _opt;
    private readonly ILogger<ExtensionsAiResumePipeline> _logger;

    public ExtensionsAiResumePipeline(IOptions<OllamaOpenAiOptions> options, ILogger<ExtensionsAiResumePipeline> logger)
    {
        _opt = options.Value;
        _logger = logger;
        var client = new OpenAIClient(
            new ApiKeyCredential(_opt.ApiKey),
            new OpenAIClientOptions { Endpoint = new Uri(_opt.Endpoint.TrimEnd('/')) });
        _chatClient = client.GetChatClient(_opt.ChatModel).AsIChatClient();
    }

    public OptimizationFramework Framework => OptimizationFramework.MicrosoftExtensionsAi;

    public async Task<ResumeOptimizationResult> ExecuteAsync(ResumeOptimizationRequest request, CancellationToken cancellationToken)
    {
        var correlationId = request.CorrelationId ?? throw new InvalidOperationException("CorrelationId is required.");

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linked.CancelAfter(TimeSpan.FromSeconds(_opt.RequestTimeoutSeconds));

        var steps = new List<string>();
        var roundTrips = 0;

        async Task<string> CompleteAsync(string step, string userPrompt)
        {
            steps.Add(step);
            roundTrips++;
            _logger.LogInformation("MEAI step {Step} correlation {CorrelationId}", step, correlationId);

            var messages = new List<ChatMessage>
            {
                new(ChatRole.System, "You are an expert resume ATS coach. " + ResumePromptLibrary.JsonOnlyGuard),
                new(ChatRole.User, userPrompt)
            };

            var response = await _chatClient
                .GetResponseAsync(messages, new ChatOptions { Temperature = 0.25f }, linked.Token)
                .ConfigureAwait(false);

            return response.Text;
        }

        var p1 = await CompleteAsync("parse-ats", ResumePromptLibrary.StageParseAndAts(request.ResumeText, request.JobDescriptionText)).ConfigureAwait(false);
        var dto1 = ModelJsonExtractor.DeserializeRequired<ParseAndAtsDto>(ModelJsonExtractor.ExtractJsonObject(p1));

        var p2 = await CompleteAsync("skills", ResumePromptLibrary.StageSkillsAndSuggestions(request.ResumeText, request.JobDescriptionText)).ConfigureAwait(false);
        var dto2 = ModelJsonExtractor.DeserializeRequired<SkillsAndSuggestionsDto>(ModelJsonExtractor.ExtractJsonObject(p2));

        var prior = ModelJsonExtractor.ExtractJsonObject(p1) + "\n" + ModelJsonExtractor.ExtractJsonObject(p2);
        var p3 = await CompleteAsync("final", ResumePromptLibrary.StageFinal(request.ResumeText, request.JobDescriptionText, prior)).ConfigureAwait(false);
        var dto3 = ModelJsonExtractor.DeserializeRequired<FinalNarrativeDto>(ModelJsonExtractor.ExtractJsonObject(p3));

        var approx = ApproxTokens(p1 + p2 + p3);
        return new ResumeOptimizationResult(
            correlationId,
            OptimizationFramework.MicrosoftExtensionsAi,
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
                approx,
                roundTrips,
                UsedToolCalling: false,
                UsedStreaming: false,
                UsedVectorMemory: false,
                LastErrorCode: null,
                Extra: null));
    }

    private static int ApproxTokens(string text) => Math.Max(1, text.Length / 4);
}
