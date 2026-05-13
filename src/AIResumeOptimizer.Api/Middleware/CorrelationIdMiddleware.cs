namespace AIResumeOptimizer.Api.Middleware;

public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string HeaderName = "X-Correlation-ID";

    public async Task InvokeAsync(HttpContext context)
    {
        if (!context.Request.Headers.TryGetValue(HeaderName, out var existing) || string.IsNullOrWhiteSpace(existing))
        {
            existing = Guid.NewGuid().ToString("N");
            context.Request.Headers[HeaderName] = existing;
        }

        context.Response.Headers[HeaderName] = existing;
        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = existing.ToString()! }))
        {
            await next(context).ConfigureAwait(false);
        }
    }
}
