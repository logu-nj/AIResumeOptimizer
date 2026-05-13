using AIResumeOptimizer.Domain;

namespace AIResumeOptimizer.Application.Abstractions;

public interface IOptimizationResultCache
{
    ValueTask<ResumeOptimizationResult?> TryGetAsync(string cacheKey, CancellationToken cancellationToken);

    ValueTask SetAsync(string cacheKey, ResumeOptimizationResult result, TimeSpan ttl, CancellationToken cancellationToken);
}
