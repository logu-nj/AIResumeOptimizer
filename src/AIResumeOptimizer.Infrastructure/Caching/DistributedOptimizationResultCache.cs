using System.Text.Json;
using AIResumeOptimizer.Application.Abstractions;
using AIResumeOptimizer.Domain;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace AIResumeOptimizer.Infrastructure.Caching;

public sealed class DistributedOptimizationResultCache(
    IDistributedCache cache,
    ILogger<DistributedOptimizationResultCache> logger) : IOptimizationResultCache
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public async ValueTask<ResumeOptimizationResult?> TryGetAsync(string cacheKey, CancellationToken cancellationToken)
    {
        var bytes = await cache.GetAsync(cacheKey, cancellationToken).ConfigureAwait(false);
        if (bytes is null || bytes.Length == 0)
            return null;

        try
        {
            return JsonSerializer.Deserialize<ResumeOptimizationResult>(bytes, Json);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to deserialize cached optimization {Key}", cacheKey);
            return null;
        }
    }

    public async ValueTask SetAsync(string cacheKey, ResumeOptimizationResult result, TimeSpan ttl, CancellationToken cancellationToken)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(result, Json);
        await cache.SetAsync(cacheKey, bytes, new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = ttl }, cancellationToken)
            .ConfigureAwait(false);
    }
}
