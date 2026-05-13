namespace AIResumeOptimizer.Domain;

public enum OptimizationRunStatus
{
    Queued = 0,
    Running = 1,
    Succeeded = 2,
    Failed = 3,
    PartiallySucceeded = 4,
    Cancelled = 5
}
