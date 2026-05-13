namespace AIResumeOptimizer.Domain;

public sealed record ResumeOptimizationRequest(
    string ResumeText,
    string JobDescriptionText,
    OptimizationFramework Framework,
    Guid? TenantId = null,
    Guid? CorrelationId = null);

public sealed record ParsedResume(
    string Headline,
    List<string> Sections,
    List<string> Skills,
    string NormalizedPlainText);

public sealed record AtsAnalysisResult(
    List<string> Strengths,
    List<string> Risks,
    int EstimatedAtsScore,
    string Rationale);

public sealed record SkillMatchingResult(
    List<string> MatchedSkills,
    List<string> TransferableSkills,
    List<string> Gaps);

public sealed record WorkflowDiagnostics(
    List<string> StepsExecuted,
    int ApproximatePromptTokens,
    int LlmRoundTripCount,
    bool UsedToolCalling,
    bool UsedStreaming,
    bool UsedVectorMemory,
    string? LastErrorCode,
    Dictionary<string, string>? Extra);

public sealed record ResumeOptimizationResult(
    Guid CorrelationId,
    OptimizationFramework Framework,
    ParsedResume ParsedResume,
    AtsAnalysisResult AtsAnalysis,
    SkillMatchingResult SkillMatching,
    List<string> MissingKeywords,
    List<string> ImprovementSuggestions,
    List<string> ClarificationQuestions,
    string FinalOptimizedSummary,
    string MemoryContextDigest,
    WorkflowDiagnostics Diagnostics);
