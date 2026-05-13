namespace AIResumeOptimizer.Domain;

/// <summary>
/// Which orchestration stack executes the same business flow.
/// Used for keyed DI and comparative telemetry.
/// </summary>
public enum OptimizationFramework
{
    SemanticKernel = 0,
    AutoGen = 1,
    KernelMemory = 2,
    MicrosoftExtensionsAi = 3
}
