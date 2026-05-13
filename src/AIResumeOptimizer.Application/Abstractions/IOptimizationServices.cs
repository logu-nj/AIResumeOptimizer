using AIResumeOptimizer.Domain;

namespace AIResumeOptimizer.Application.Abstractions;

public interface IResumeOptimizationPipeline
{
    OptimizationFramework Framework { get; }

    Task<ResumeOptimizationResult> ExecuteAsync(ResumeOptimizationRequest request, CancellationToken cancellationToken);
}

public interface IOptimizationPipelineResolver
{
    IResumeOptimizationPipeline Resolve(OptimizationFramework framework);
}

public interface IOptimizationRunRepository
{
    Task SaveAsync(OptimizationRunEntity run, CancellationToken cancellationToken);

    Task<OptimizationRunEntity?> GetAsync(Guid id, CancellationToken cancellationToken);
}

public sealed record OptimizationRunEntity(
    Guid Id,
    OptimizationFramework Framework,
    OptimizationRunStatus Status,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    string RequestFingerprint,
    string? ResultJson,
    string? ErrorDetail);
