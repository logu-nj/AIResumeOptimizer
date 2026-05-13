namespace AIResumeOptimizer.Application.Prompting;

/// <summary>
/// Intermediate JSON shapes returned by prompts (not the public API contract).
/// </summary>
public sealed class ParseAndAtsDto
{
    public string Headline { get; set; } = "";
    public List<string> Sections { get; set; } = new();
    public List<string> Skills { get; set; } = new();
    public string NormalizedPlainText { get; set; } = "";
    public List<string> AtsStrengths { get; set; } = new();
    public List<string> AtsRisks { get; set; } = new();
    public int EstimatedAtsScore { get; set; }
    public string AtsRationale { get; set; } = "";
}

public sealed class SkillsAndSuggestionsDto
{
    public List<string> MatchedSkills { get; set; } = new();
    public List<string> TransferableSkills { get; set; } = new();
    public List<string> Gaps { get; set; } = new();
    public List<string> MissingKeywords { get; set; } = new();
    public List<string> ImprovementSuggestions { get; set; } = new();
}

public sealed class FinalNarrativeDto
{
    public List<string> ClarificationQuestions { get; set; } = new();
    public string FinalOptimizedSummary { get; set; } = "";
    public string MemoryContextDigest { get; set; } = "";
}
