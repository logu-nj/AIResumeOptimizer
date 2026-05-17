namespace AIResumeOptimizer.Application.Prompting;

public static class ResumePromptLibrary
{
    public const string JsonOnlyGuard =
        "You must reply with a single JSON object only. No markdown fences, no commentary.";

    public static string StageParseAndAts(string resume, string jobDescription) =>
        JsonOnlyGuard +
        """

Task: parse the resume into headline, sections, skills, normalizedPlainText (single paragraph),
and perform ATS-oriented analysis vs the job description.
Schema:
{
  "headline": string,
  "sections": string[],
  "skills": string[],
  "normalizedPlainText": string,
  "atsStrengths": string[],
  "atsRisks": string[],
  "estimatedAtsScore": number,
  "atsRationale": string
}

RESUME:
""" + resume + """

JOB_DESCRIPTION:
""" + jobDescription;

    public static string StageSkillsAndSuggestions(string resume, string jobDescription) =>
        JsonOnlyGuard +
        """

Task: compare resume vs job description for skills, gaps, missing keywords, and concrete improvement suggestions.
Schema:
{
  "matchedSkills": string[],
  "transferableSkills": string[],
  "gaps": string[],
  "missingKeywords": string[],
  "improvementSuggestions": string[]
}

RESUME:
""" + resume + """

JOB_DESCRIPTION:
""" + jobDescription;

    public static string StageFinal(string resume, string jobDescription, string priorContext) =>
        JsonOnlyGuard +
        """

Task: propose clarification questions for the candidate, a concise optimized summary,
and a short digest of what context mattered (simulating memory recall).
Schema:
{
  "clarificationQuestions": string[],
  "finalOptimizedSummary": string,
  "memoryContextDigest": string
}

PRIOR_ANALYSIS_CONTEXT:
""" + priorContext + """

RESUME:
""" + resume + """

JOB_DESCRIPTION:
""" + jobDescription;

    public static string KernelMemoryAsk(string resume, string jobDescription) =>
        JsonOnlyGuard +
        """

You are an expert resume coach with access to indexed resume and job description chunks.
Return a single JSON object exactly matching this schema:
{
  "headline": "string",
  "sections": ["string"],
  "skills": ["string"],
  "normalizedPlainText": "string",
  "atsStrengths": ["string"],
  "atsRisks": ["string"],
  "estimatedAtsScore": 0,
  "atsRationale": "string",
  "matchedSkills": ["string"],
  "transferableSkills": ["string"],
  "gaps": ["string"],
  "missingKeywords": ["string"],
  "improvementSuggestions": ["string"],
  "clarificationQuestions": ["string"],
  "finalOptimizedSummary": "string",
  "memoryContextDigest": "string"
}

RESUME (verbatim for grounding):
""" + resume + """

JOB_DESCRIPTION (verbatim for grounding):
""" + jobDescription;
}
