using System.ComponentModel;
using System.Text.Json;
using Microsoft.SemanticKernel;

namespace AIResumeOptimizer.Infrastructure.SemanticKernelPlugins;

/// <summary>
/// Demonstrates SK "tools as functions": deterministic, testable side-car computations
/// that the planner can invoke alongside LLM steps (reduces hallucination for countable facts).
/// </summary>
public sealed class ResumeSignalPlugin
{
    [KernelFunction]
    [Description("Compute deterministic resume metrics (length, rough token estimate).")]
    public string EstimateMetrics(string text)
    {
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length;
        var payload = new { lines, chars = text.Length, approxTokens = Math.Max(1, text.Length / 4) };
        return JsonSerializer.Serialize(payload);
    }
}
