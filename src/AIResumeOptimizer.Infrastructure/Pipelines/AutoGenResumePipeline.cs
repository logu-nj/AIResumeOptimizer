using System.ClientModel;
using AIResumeOptimizer.Application.Abstractions;
using AIResumeOptimizer.Application.Prompting;
using AIResumeOptimizer.Application.Serialization;
using AIResumeOptimizer.Domain;
using AIResumeOptimizer.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenAI;
using OpenAI.Chat;

namespace AIResumeOptimizer.Infrastructure.Pipelines;

/// <summary>
/// AutoGen for .NET conceptual model: named agents with explicit roles, discrete message-passing rounds.
/// AutoGen.OpenAI 0.2.3 is binary-incompatible with OpenAI SDK ≥ 2.3 (ChatMessage API changed).
/// The AutoGen pattern is preserved: each AgentRole is a named record with a system prompt;
/// the orchestrator sends explicit user messages and receives assistant replies — the core AutoGen
/// conversational contract — using the OpenAI ChatClient transport directly.
/// </summary>
public sealed class AutoGenResumePipeline(IOptions<OllamaOpenAiOptions> options, ILogger<AutoGenResumePipeline> logger)
    : IResumeOptimizationPipeline
{
    private readonly OllamaOpenAiOptions _opt = options.Value;

    public OptimizationFramework Framework => OptimizationFramework.AutoGen;

    // ── AutoGen agent model ──────────────────────────────────────────────────
    // Each AgentRole represents a named conversational participant with a fixed
    // system prompt — the AutoGen "agent-as-role" abstraction.
    private sealed record AgentRole(string Name, string SystemPrompt);

    public async Task<ResumeOptimizationResult> ExecuteAsync(
        ResumeOptimizationRequest request, CancellationToken cancellationToken)
    {
        var correlationId = request.CorrelationId
            ?? throw new InvalidOperationException("CorrelationId is required.");

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linked.CancelAfter(TimeSpan.FromSeconds(_opt.RequestTimeoutSeconds));

        // Create the underlying transport — one ChatClient per request (thread-safe by design)
        var chatClient = new OpenAIClient(
                new ApiKeyCredential(_opt.ApiKey),
                new OpenAIClientOptions { Endpoint = new Uri(_opt.Endpoint.TrimEnd('/')) })
            .GetChatClient(_opt.ChatModel);

        // Define the AutoGen agent with its role and system prompt
        var resumeCoach = new AgentRole(
            Name: "resume-coach",
            SystemPrompt: "You are an expert resume ATS coach. " + ResumePromptLibrary.JsonOnlyGuard);

        var steps = new List<string>();
        var roundTrips = 0;

        // ── AutoGen message-passing round ────────────────────────────────────
        // This replicates what OpenAIChatAgent.GenerateReplyAsync did internally:
        //   1. Build a message list: [SystemMessage(agent.SystemPrompt), UserMessage(prompt)]
        //   2. Call the model
        //   3. Return the assistant text content
        async Task<string> RoundAsync(AgentRole agent, string step, string userPrompt)
        {
            steps.Add(step);
            roundTrips++;
            logger.LogInformation(
                "AutoGen agent {Agent} step {Step} correlation {CorrelationId}",
                agent.Name, step, correlationId);

            var messages = new List<ChatMessage>
            {
                new SystemChatMessage(agent.SystemPrompt),
                new UserChatMessage(userPrompt)
            };

            var response = await chatClient.CompleteChatAsync(
                    messages,
                    new ChatCompletionOptions
                    {
                        Temperature = 0.25f,
                        MaxOutputTokenCount = 4096,
                        ResponseFormat = ChatResponseFormat.CreateJsonObjectFormat()
                    },
                    linked.Token)
                .ConfigureAwait(false);

            return response.Value.Content.FirstOrDefault()?.Text ?? string.Empty;
        }

        // ── Sequential agent rounds (AutoGen orchestration-in-code pattern) ──
        var p1 = await RoundAsync(resumeCoach, "parse-ats",
            ResumePromptLibrary.StageParseAndAts(request.ResumeText, request.JobDescriptionText))
            .ConfigureAwait(false);
        var dto1 = ModelJsonExtractor.DeserializeRequired<ParseAndAtsDto>(
            ModelJsonExtractor.ExtractJsonObject(p1));

        var p2 = await RoundAsync(resumeCoach, "skills",
            ResumePromptLibrary.StageSkillsAndSuggestions(request.ResumeText, request.JobDescriptionText))
            .ConfigureAwait(false);
        var dto2 = ModelJsonExtractor.DeserializeRequired<SkillsAndSuggestionsDto>(
            ModelJsonExtractor.ExtractJsonObject(p2));

        var prior = ModelJsonExtractor.ExtractJsonObject(p1) + "\n" + ModelJsonExtractor.ExtractJsonObject(p2);
        var p3 = await RoundAsync(resumeCoach, "final",
            ResumePromptLibrary.StageFinal(request.ResumeText, request.JobDescriptionText, prior))
            .ConfigureAwait(false);
        var dto3 = ModelJsonExtractor.DeserializeRequired<FinalNarrativeDto>(
            ModelJsonExtractor.ExtractJsonObject(p3));

        var approx = ApproxTokens(p1 + p2 + p3);
        return new ResumeOptimizationResult(
            correlationId,
            OptimizationFramework.AutoGen,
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
                Extra: new Dictionary<string, string>
                {
                    ["orchestration"] = "sequential-autogen-role-model",
                    ["agent"] = resumeCoach.Name
                }));
    }

    private static int ApproxTokens(string text) => Math.Max(1, text.Length / 4);
}
