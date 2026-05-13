using AIResumeOptimizer.Application.Orchestration;
using AIResumeOptimizer.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AIResumeOptimizer.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class OptimizeController : ControllerBase
{
    public sealed record OptimizeRequest(
        string ResumeText,
        string JobDescriptionText,
        OptimizationFramework Framework,
        Guid? TenantId,
        Guid? CorrelationId);

    [HttpPost]
    [EnableRateLimiting("optimize")]
    [ProducesResponseType(typeof(ResumeOptimizationResult), StatusCodes.Status200OK)]
    public async Task<ActionResult<ResumeOptimizationResult>> PostAsync(
        [FromBody] OptimizeRequest request,
        [FromServices] ResumeOptimizationCoordinator coordinator,
        CancellationToken cancellationToken)
    {
        var cmd = new ResumeOptimizationRequest(
            request.ResumeText,
            request.JobDescriptionText,
            request.Framework,
            request.TenantId,
            request.CorrelationId);

        var result = await coordinator.OptimizeAsync(cmd, cancellationToken).ConfigureAwait(false);
        return Ok(result);
    }
}
