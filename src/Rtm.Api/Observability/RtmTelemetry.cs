using System.Diagnostics;
using System.Diagnostics.Metrics;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Rtm.Api.Observability;

/// <summary>Custom traces and metrics (docs/design/03-quality-and-observability.md §3.2).</summary>
public static class RtmTelemetry
{
    public const string Name = "Rtm";

    public static readonly ActivitySource Source = new(Name);

    public static readonly Meter Meter = new(Name);

    public static readonly Counter<long> SubmissionsReceived =
        Meter.CreateCounter<long>("rtm.submissions.received", description: "Submissions accepted for validation");

    public static readonly Counter<long> SubmissionsValidated =
        Meter.CreateCounter<long>("rtm.submissions.validated", description: "Submissions with a verdict (tag verdict)");

    public static readonly Counter<long> SubmissionsFailed =
        Meter.CreateCounter<long>("rtm.submissions.failed", description: "Technical failures while validating");

    public static readonly Histogram<double> ValidationDuration =
        Meter.CreateHistogram<double>("rtm.submission.validation.duration", unit: "s");

    public static readonly Histogram<long> SubmissionSize =
        Meter.CreateHistogram<long>("rtm.submission.size", unit: "By");

    public static readonly Counter<long> ValidationFindings =
        Meter.CreateCounter<long>("rtm.validation.findings", description: "Findings by kind and severity");

    public static readonly Histogram<double> PublishDuration =
        Meter.CreateHistogram<double>("rtm.publish.duration", unit: "s");

    public static readonly Counter<long> PublishFailures =
        Meter.CreateCounter<long>("rtm.publish.failures");

    public static readonly Counter<long> DesignConflicts =
        Meter.CreateCounter<long>("rtm.design.conflicts", description: "Optimistic-concurrency conflicts (409)");

    private static long _queueDepth;
    private static long _queueInProgress;
    private static double _queueAgeSeconds;

    static RtmTelemetry()
    {
        Meter.CreateObservableGauge("rtm.submission.queue.depth", () => Interlocked.Read(ref _queueDepth));
        Meter.CreateObservableGauge("rtm.submission.queue.in_progress", () => Interlocked.Read(ref _queueInProgress));
        Meter.CreateObservableGauge("rtm.submission.queue.age", () => Volatile.Read(ref _queueAgeSeconds), unit: "s");
    }

    public static void UpdateQueue(int waiting, int inProgress, TimeSpan oldestAge)
    {
        Interlocked.Exchange(ref _queueDepth, waiting);
        Interlocked.Exchange(ref _queueInProgress, inProgress);
        Volatile.Write(ref _queueAgeSeconds, oldestAge.TotalSeconds);
    }

    public static IServiceCollection AddRtmTelemetry(this IServiceCollection services, IConfiguration configuration)
    {
        var builder = services.AddOpenTelemetry()
            .ConfigureResource(r => r.AddService(configuration["Otel:ServiceName"] ?? "rtm-api"))
            .WithTracing(t => t
                .AddSource(Name)
                .AddSource("Npgsql")
                .AddAspNetCoreInstrumentation(o => o.Filter = ctx => !ctx.Request.Path.StartsWithSegments("/health", StringComparison.Ordinal))
                .AddHttpClientInstrumentation())
            .WithMetrics(m => m
                .AddMeter(Name)
                .AddMeter("Npgsql")
                .AddAspNetCoreInstrumentation()
                .AddRuntimeInstrumentation())
            .WithLogging();

        // Exports to OTEL_EXPORTER_OTLP_ENDPOINT (default http://localhost:4317) when enabled.
        if (configuration.GetValue("Otel:Enabled", true))
        {
            builder.UseOtlpExporter();
        }

        return services;
    }
}

/// <summary>Samples the work queue for the gauges above (the key SLO signal is the age of the oldest job).</summary>
public sealed class QueueMetricsSampler(IServiceScopeFactory scopes, ILogger<QueueMetricsSampler> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var queue = scope.ServiceProvider.GetRequiredService<Rtm.Infrastructure.Queue.ISubmissionQueue>();
                var stats = await queue.GetStatisticsAsync(stoppingToken);
                RtmTelemetry.UpdateQueue(stats.Waiting, stats.InProgress, stats.OldestWaitingAge);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Log.QueueSamplingFailed(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
