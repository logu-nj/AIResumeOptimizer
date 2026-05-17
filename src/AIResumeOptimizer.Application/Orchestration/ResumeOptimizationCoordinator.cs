using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AIResumeOptimizer.Application.Abstractions;
using AIResumeOptimizer.Domain;
using Microsoft.Extensions.Logging;

namespace AIResumeOptimizer.Application.Orchestration;

public sealed class ResumeOptimizationCoordinator(
    IOptimizationPipelineResolver pipelineResolver,
    IOptimizationRunRepository runRepository,
    IOptimizationResultCache resultCache,
    ILogger<ResumeOptimizationCoordinator> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };

    public async Task<ResumeOptimizationResult> OptimizeAsync(ResumeOptimizationRequest request, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.ResumeText, nameof(request.ResumeText));
        ArgumentException.ThrowIfNullOrWhiteSpace(request.JobDescriptionText, nameof(request.JobDescriptionText));

        var correlationId = request.CorrelationId ?? Guid.NewGuid();
        request = request with { CorrelationId = correlationId };

        var fingerprint = ComputeFingerprint(request);
        var run = new OptimizationRunEntity(
            correlationId,
            request.Framework,
            OptimizationRunStatus.Running,
            DateTimeOffset.UtcNow,
            null,
            fingerprint,
            null,
            null);

        await runRepository.SaveAsync(run, cancellationToken).ConfigureAwait(false);

        try
        {
            var cacheKey = $"{fingerprint}:{request.Framework}";
            var cached = await resultCache.TryGetAsync(cacheKey, cancellationToken).ConfigureAwait(false);
            if (cached is not null)
            {
                logger.LogInformation("Cache hit for optimization {CacheKey}", cacheKey);
                var hit = run with
                {
                    Status = OptimizationRunStatus.Succeeded,
                    CompletedAt = DateTimeOffset.UtcNow,
                    ResultJson = JsonSerializer.Serialize(cached, JsonOptions)
                };
                await runRepository.SaveAsync(hit, cancellationToken).ConfigureAwait(false);
                return cached;
            }

            var pipeline = pipelineResolver.Resolve(request.Framework);
            logger.LogInformation(
                "Starting resume optimization {CorrelationId} framework {Framework}",
                correlationId,
                request.Framework);

            var result = await pipeline.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);

            await resultCache.SetAsync(cacheKey, result, TimeSpan.FromMinutes(30), cancellationToken).ConfigureAwait(false);

            var completed = run with
            {
                Status = OptimizationRunStatus.Succeeded,
                CompletedAt = DateTimeOffset.UtcNow,
                ResultJson = JsonSerializer.Serialize(result, JsonOptions)
            };
            await runRepository.SaveAsync(completed, cancellationToken).ConfigureAwait(false);

            return result;
        }
        catch (OperationCanceledException)
        {
            var cancelled = run with
            {
                Status = OptimizationRunStatus.Cancelled,
                CompletedAt = DateTimeOffset.UtcNow,
                ErrorDetail = "cancelled"
            };
            // The original token is already signalled — use None so this audit write succeeds.
            await runRepository.SaveAsync(cancelled, CancellationToken.None).ConfigureAwait(false);
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Optimization failed {CorrelationId}", correlationId);
            var failed = run with
            {
                Status = OptimizationRunStatus.Failed,
                CompletedAt = DateTimeOffset.UtcNow,
                ErrorDetail = ex.Message
            };
            await runRepository.SaveAsync(failed, cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    private static string ComputeFingerprint(ResumeOptimizationRequest request)
    {
        // Framework is an enum, always safe to call ToString(); ResumeText / JobDescriptionText
        // are validated non-null/empty before this is ever reached.
        var bytes = Encoding.UTF8.GetBytes(
            (request.ResumeText ?? string.Empty) + "\n" +
            (request.JobDescriptionText ?? string.Empty) + "\n" +
            request.Framework.ToString());
        return Convert.ToHexString(SHA256.HashData(bytes));
    }
}
