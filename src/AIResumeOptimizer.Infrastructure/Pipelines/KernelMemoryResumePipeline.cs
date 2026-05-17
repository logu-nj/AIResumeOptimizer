using AIResumeOptimizer.Application.Abstractions;
using AIResumeOptimizer.Application.Prompting;
using AIResumeOptimizer.Application.Serialization;
using AIResumeOptimizer.Domain;
using AIResumeOptimizer.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.KernelMemory;

namespace AIResumeOptimizer.Infrastructure.Pipelines;

/// <summary>
/// Kernel Memory path: ingestion + vector retrieval + grounded answering.
/// Demonstrates memory inconsistency controls (per-request index isolation) and citation-backed answers.
/// </summary>
public sealed class KernelMemoryResumePipeline(
    IKernelMemory memory,
    IOptions<OllamaOpenAiOptions> options,
    ILogger<KernelMemoryResumePipeline> logger) : IResumeOptimizationPipeline
{
    private readonly OllamaOpenAiOptions _opt = options.Value;

    public OptimizationFramework Framework => OptimizationFramework.KernelMemory;

    public async Task<ResumeOptimizationResult> ExecuteAsync(ResumeOptimizationRequest request, CancellationToken cancellationToken)
    {
        var correlationId = request.CorrelationId ?? throw new InvalidOperationException("CorrelationId is required.");

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linked.CancelAfter(TimeSpan.FromSeconds(_opt.RequestTimeoutSeconds));

        var index = $"resumeopt-{correlationId:N}";
        var steps = new List<string> { "km-index-create" };

        ResumeOptimizationResult? built = null;
        try
        {
            var resumeDocId = await memory
                .ImportTextAsync(
                    request.ResumeText,
                    documentId: $"resume-{correlationId:N}",
                    new TagCollection(),
                    index: index,
                    steps: null,
                    context: null,
                    linked.Token)
                .ConfigureAwait(false);

            var jdDocId = await memory
                .ImportTextAsync(
                    request.JobDescriptionText,
                    documentId: $"jd-{correlationId:N}",
                    new TagCollection(),
                    index: index,
                    steps: null,
                    context: null,
                    linked.Token)
                .ConfigureAwait(false);

            steps.Add("km-import-resume");
            steps.Add("km-import-jd");

            await WaitForDocumentsAsync(memory, index, new[] { resumeDocId, jdDocId }, linked.Token).ConfigureAwait(false);
            steps.Add("km-ingestion-ready");

            var answer = await memory
                .AskAsync(
                    question: ResumePromptLibrary.KernelMemoryAsk(request.ResumeText, request.JobDescriptionText),
                    index: index,
                    cancellationToken: linked.Token)
                .ConfigureAwait(false);

            steps.Add("km-ask");
            var res = answer.Result.Replace("```json", "").Replace("```","").Trim(); 
            var json = ModelJsonExtractor.TryExtractJsonObject(answer.Result);
            if (json is null)
            {
                // The model either returned no JSON or the response was truncated before
                // the closing brace. Log the first 400 chars to aid diagnosis.
                var preview = string.IsNullOrWhiteSpace(answer.Result)
                    ? "<empty>"
                    : answer.Result[..Math.Min(answer.Result.Length, 400)];
                logger.LogWarning(
                    "KernelMemory answer did not contain complete JSON (correlation {CorrelationId}). " +
                    "Raw preview: {Preview}", correlationId, preview);
                throw new InvalidOperationException(
                    $"Kernel Memory answer did not contain a complete JSON object. " +
                    $"The model output may have been truncated. Preview: {preview}");
            }
            var consolidated = ModelJsonExtractor.DeserializeRequired<KernelMemoryConsolidatedResponse>(json);

            var approx = ApproxTokens(answer.Result);
            var citationSummary = answer.RelevantSources is { Count: > 0 }
                ? string.Join(" | ", answer.RelevantSources.Select(c => $"{c.SourceName}:{c.Partitions?.Count ?? 0}p"))
                : "no-citations";

            built = new ResumeOptimizationResult(
                correlationId,
                OptimizationFramework.KernelMemory,
                new ParsedResume(consolidated.Headline, consolidated.Sections, consolidated.Skills, consolidated.NormalizedPlainText),
                new AtsAnalysisResult(consolidated.AtsStrengths, consolidated.AtsRisks, consolidated.EstimatedAtsScore, consolidated.AtsRationale),
                new SkillMatchingResult(consolidated.MatchedSkills, consolidated.TransferableSkills, consolidated.Gaps),
                consolidated.MissingKeywords,
                consolidated.ImprovementSuggestions,
                consolidated.ClarificationQuestions,
                consolidated.FinalOptimizedSummary,
                consolidated.MemoryContextDigest + " | citations:" + citationSummary,
                new WorkflowDiagnostics(
                    steps,
                    approx,
                    LlmRoundTripCount: 1,
                    UsedToolCalling: false,
                    UsedStreaming: false,
                    UsedVectorMemory: true,
                    LastErrorCode: string.IsNullOrWhiteSpace(answer.NoResultReason) ? null : answer.NoResultReason,
                    Extra: new Dictionary<string, string> { ["index"] = index }));
        }
        finally
        {
            try
            {
                await memory.DeleteIndexAsync(index, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to delete Kernel Memory index {Index}", index);
            }
        }

        return built ?? throw new InvalidOperationException("Kernel Memory pipeline did not produce a result.");
    }

    private static async Task WaitForDocumentsAsync(IKernelMemory memory, string index, IReadOnlyList<string> docIds, CancellationToken ct)
    {
        for (var attempt = 0; attempt < 120; attempt++)
        {
            var allReady = true;
            foreach (var id in docIds)
            {
                if (!await memory.IsDocumentReadyAsync(id, index, ct).ConfigureAwait(false))
                {
                    allReady = false;
                    break;
                }
            }

            if (allReady)
                return;

            await Task.Delay(TimeSpan.FromMilliseconds(500), ct).ConfigureAwait(false);
        }

        throw new TimeoutException("Kernel Memory ingestion did not complete in time.");
    }

    private static int ApproxTokens(string text) => Math.Max(1, text.Length / 4);
}
