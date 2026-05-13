using System.ClientModel;
using AIResumeOptimizer.Application.Abstractions;
using AIResumeOptimizer.Application.Prompting;
using AIResumeOptimizer.Application.Serialization;
using AIResumeOptimizer.Domain;
using AIResumeOptimizer.Infrastructure.Configuration;
using AutoGen.Core;
using AutoGen.OpenAI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenAI;
using OpenAI.Chat;

namespace AIResumeOptimizer.Infrastructure.Pipelines;

/// <summary>
/// AutoGen for .NET models agents as conversational participants with explicit message contracts.
/// This sample uses sequential <see cref="IAgent.GenerateReplyAsync"/> calls (orchestration in code),
/// capped by host-level timeouts and max rounds for loop safety.
/// </summary>
public sealed class AutoGenResumePipeline(IOptions<OllamaOpenAiOptions> options, ILogger<AutoGenResumePipeline> logger)
    : IResumeOptimizationPipeline
{
    private readonly OllamaOpenAiOptions _opt = options.Value;

    public OptimizationFramework Framework => OptimizationFramework.AutoGen;

    public async Task<ResumeOptimizationResult> ExecuteAsync(ResumeOptimizationRequest request, CancellationToken cancellationToken)
    {
        var correlationId = request.CorrelationId ?? throw new InvalidOperationException("CorrelationId is required.");

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linked.CancelAfter(TimeSpan.FromSeconds(_opt.RequestTimeoutSeconds));

        var openAi = new OpenAIClient(
            new ApiKeyCredential(_opt.ApiKey),
            new OpenAIClientOptions { Endpoint = new Uri(_opt.Endpoint.TrimEnd('/')) });
        var chat = openAi.GetChatClient(_opt.ChatModel);

        var agent = new OpenAIChatAgent(
            chat,
            name: "resume-coach",
            systemMessage: "You are an expert resume ATS coach. " + ResumePromptLibrary.JsonOnlyGuard,
            temperature: 0.25f,
            maxTokens: 4096,
            responseFormat: ChatResponseFormat.CreateJsonObjectFormat(),
            seed: null,
            functions: null);

        var steps = new List<string>();
        var roundTrips = 0;

        async Task<string> RoundAsync(string step, string prompt)
        {
            steps.Add(step);
            roundTrips++;
            logger.LogInformation("AutoGen step {Step} correlation {CorrelationId}", step, correlationId);

            var reply = await agent
                .GenerateReplyAsync(new[] { new TextMessage(Role.User, prompt) }, new GenerateReplyOptions(), linked.Token)
                .ConfigureAwait(false);

            return reply.GetContent() ?? "";
        }

        var p1 = await RoundAsync("parse-ats", ResumePromptLibrary.StageParseAndAts(request.ResumeText, request.JobDescriptionText)).ConfigureAwait(false);
        var dto1 = ModelJsonExtractor.DeserializeRequired<ParseAndAtsDto>(ModelJsonExtractor.ExtractJsonObject(p1));

        var p2 = await RoundAsync("skills", ResumePromptLibrary.StageSkillsAndSuggestions(request.ResumeText, request.JobDescriptionText)).ConfigureAwait(false);
        var dto2 = ModelJsonExtractor.DeserializeRequired<SkillsAndSuggestionsDto>(ModelJsonExtractor.ExtractJsonObject(p2));

        var prior = ModelJsonExtractor.ExtractJsonObject(p1) + "\n" + ModelJsonExtractor.ExtractJsonObject(p2);
        var p3 = await RoundAsync("final", ResumePromptLibrary.StageFinal(request.ResumeText, request.JobDescriptionText, prior)).ConfigureAwait(false);
        var dto3 = ModelJsonExtractor.DeserializeRequired<FinalNarrativeDto>(ModelJsonExtractor.ExtractJsonObject(p3));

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
                UsedVectorMemory: true,
                LastErrorCode: null,
                Extra: new Dictionary<string, string> { ["orchestration"] = "sequential-autogen-openai-chat-agent" }));
    }

    private static int ApproxTokens(string text) => Math.Max(1, text.Length / 4);
}
