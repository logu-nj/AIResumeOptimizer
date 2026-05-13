using AIResumeOptimizer.Domain;
using Microsoft.EntityFrameworkCore;

namespace AIResumeOptimizer.Infrastructure.Persistence;

public sealed class OptimizationDbContext(DbContextOptions<OptimizationDbContext> options) : DbContext(options)
{
    public DbSet<OptimizationRunDao> OptimizationRuns => Set<OptimizationRunDao>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OptimizationRunDao>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.RequestFingerprint).HasMaxLength(128);
            e.Property(x => x.ResultJson).HasColumnType("text");
            e.Property(x => x.ErrorDetail).HasMaxLength(4000);
        });
    }
}

public sealed class OptimizationRunDao
{
    public Guid Id { get; set; }

    public OptimizationFramework Framework { get; set; }

    public OptimizationRunStatus Status { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }

    public string RequestFingerprint { get; set; } = "";

    public string? ResultJson { get; set; }

    public string? ErrorDetail { get; set; }
}
