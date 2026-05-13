using AIResumeOptimizer.Application.Abstractions;
using AIResumeOptimizer.Domain;

namespace AIResumeOptimizer.Infrastructure.Pipelines;

public sealed class OptimizationPipelineResolver(IEnumerable<IResumeOptimizationPipeline> pipelines) : IOptimizationPipelineResolver
{
    private readonly IReadOnlyDictionary<OptimizationFramework, IResumeOptimizationPipeline> _byFramework =
        pipelines.ToDictionary(p => p.Framework);

    public IResumeOptimizationPipeline Resolve(OptimizationFramework framework) =>
        _byFramework.TryGetValue(framework, out var p)
            ? p
            : throw new NotSupportedException($"No pipeline registered for {framework}.");
}
