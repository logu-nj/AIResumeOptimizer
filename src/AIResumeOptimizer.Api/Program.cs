using System.Text.Json.Serialization;
using AIResumeOptimizer.Api.Middleware;
using AIResumeOptimizer.Infrastructure;
using AIResumeOptimizer.Infrastructure.Persistence;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(o =>
{
    o.JsonWriterOptions = new System.Text.Json.JsonWriterOptions { Indented = false };
    o.IncludeScopes = true;
});

builder.Services.AddControllers().AddJsonOptions(o =>
{
    o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "AI Resume ATS Optimizer",
        Version = "v1",
        Description = "Comparative orchestration across Semantic Kernel, AutoGen for .NET, Kernel Memory, and Microsoft.Extensions.AI."
    });
});

builder.Services.AddRateLimiter(o =>
{
    o.AddFixedWindowLimiter("optimize", lim =>
    {
        lim.PermitLimit = 30;
        lim.Window = TimeSpan.FromMinutes(1);
        lim.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        lim.QueueLimit = 10;
    });
});

builder.Services.AddResumeOptimizerInfrastructure(builder.Configuration, builder.Environment);

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseRateLimiter();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "healthy", utc = DateTime.UtcNow }));

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<OptimizationDbContext>();
    await db.Database.EnsureCreatedAsync().ConfigureAwait(false);
}

await app.RunAsync().ConfigureAwait(false);

public partial class Program;
