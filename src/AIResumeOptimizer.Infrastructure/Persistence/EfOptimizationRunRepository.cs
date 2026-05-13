using AIResumeOptimizer.Application.Abstractions;
using AIResumeOptimizer.Domain;
using Microsoft.EntityFrameworkCore;

namespace AIResumeOptimizer.Infrastructure.Persistence;

public sealed class EfOptimizationRunRepository(OptimizationDbContext db) : IOptimizationRunRepository
{
    public async Task<OptimizationRunEntity?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await db.OptimizationRuns.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken).ConfigureAwait(false);
        return row is null ? null : Map(row);
    }

    public async Task SaveAsync(OptimizationRunEntity run, CancellationToken cancellationToken)
    {
        var existing = await db.OptimizationRuns.FirstOrDefaultAsync(x => x.Id == run.Id, cancellationToken).ConfigureAwait(false);
        var dao = Map(run);
        if (existing is null)
        {
            db.OptimizationRuns.Add(dao);
        }
        else
        {
            db.Entry(existing).CurrentValues.SetValues(dao);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static OptimizationRunDao Map(OptimizationRunEntity run) => new()
    {
        Id = run.Id,
        Framework = run.Framework,
        Status = run.Status,
        StartedAt = run.StartedAt,
        CompletedAt = run.CompletedAt,
        RequestFingerprint = run.RequestFingerprint,
        ResultJson = run.ResultJson,
        ErrorDetail = run.ErrorDetail
    };

    private static OptimizationRunEntity Map(OptimizationRunDao dao) => new(
        dao.Id,
        dao.Framework,
        dao.Status,
        dao.StartedAt,
        dao.CompletedAt,
        dao.RequestFingerprint,
        dao.ResultJson,
        dao.ErrorDetail);
}
