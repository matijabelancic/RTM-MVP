using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Rtm.Api.Endpoints;
using Rtm.Api.Hosting;
using Rtm.Api.Observability;
using Rtm.Api.Services;
using Rtm.Api.Worker;
using Rtm.Infrastructure;
using Rtm.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRtmInfrastructure(builder.Configuration);
builder.Services.AddRtmTelemetry(builder.Configuration);
builder.Services.AddRtmAuth(builder.Configuration, out var authEnabled);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();

builder.Services.AddScoped<PublishService>();
builder.Services.AddSingleton<ValidatorCache>();
builder.Services.AddSingleton<WorkerHeartbeat>();
builder.Services.AddHostedService<SubmissionValidationWorker>();
builder.Services.AddHostedService<QueueMetricsSampler>();
builder.Services.AddHealthChecks().AddCheck<ReadinessCheck>("ready", tags: ["ready"]);

var app = builder.Build();

app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi();
app.UseSwaggerUI(o =>
{
    o.SwaggerEndpoint("/openapi/v1.json", "RTM API v1");
    o.RoutePrefix = "swagger";
});

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") });

app.MapDictionaryEndpoints();
app.MapDesignEndpoints();
app.MapPublishingEndpoints(app.Configuration);

if (!authEnabled)
{
    app.Logger.LogWarning("Auth:Authority is not configured: all endpoints allow anonymous access. Do not run like this outside development.");
}

// MVP convenience: create the schema on start. Replace with EF migrations before the first shared environment.
if (app.Configuration.GetValue("Database:EnsureCreated", false))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<RtmDbContext>().Database.EnsureCreatedAsync();
}

await app.RunAsync();

/// <summary>Entry point; public for WebApplicationFactory-based integration tests.</summary>
public partial class Program
{
}
