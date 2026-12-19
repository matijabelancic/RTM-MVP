using System.Diagnostics;
using Microsoft.Extensions.Options;
using Rtm.Api.Observability;
using Rtm.Domain.Submissions;
using Rtm.Infrastructure.Persistence;
using Rtm.Infrastructure.Queue;
using Rtm.Infrastructure.Storage;
using Rtm.Validation;

namespace Rtm.Api.Worker;

/// <summary>
/// Claims submissions from the PostgreSQL work queue and validates them. Runs in the API process for the MVP;
/// it has no HTTP dependencies, so it can run in a separate deployment of the same image (Worker:Enabled).
/// </summary>
public sealed class SubmissionValidationWorker(
    IServiceScopeFactory scopes,
    IOptions<SubmissionQueueOptions> options,
    ValidatorCache validators,
    WorkerHeartbeat heartbeat,
    TimeProvider time,
    ILogger<SubmissionValidationWorker> logger) : BackgroundService
{
    private static readonly ValidationOptions ValidationOptions = new();

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            return Task.CompletedTask;
        }

        var loops = Enumerable.Range(0, Math.Max(1, options.Value.Parallelism)).Select(_ => LoopAsync(stoppingToken));
        return Task.WhenAll(loops);
    }

    private async Task LoopAsync(CancellationToken ct)
    {
        await Task.Yield();
        while (!ct.IsCancellationRequested)
        {
            heartbeat.Beat();
            var worked = false;
            try
            {
                worked = await ProcessNextAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                Log.WorkerLoopError(logger, ex);
            }

            if (!worked)
            {
                try
                {
                    await Task.Delay(options.Value.IdleDelay, time, ct);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    private async Task<bool> ProcessNextAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var queue = scope.ServiceProvider.GetRequiredService<ISubmissionQueue>();
        var db = scope.ServiceProvider.GetRequiredService<RtmDbContext>();
        var blobs = scope.ServiceProvider.GetRequiredService<IBlobStore>();

        var submission = await queue.ClaimNextAsync(ct);
        if (submission is null)
        {
            return false;
        }

        // Continue the trace started by the upload request.
        ActivityContext.TryParse(submission.TraceParent, null, out var parent);
        using var activity = RtmTelemetry.Source.StartActivity("submission.validate", ActivityKind.Consumer, parent);
        activity?.SetTag("submission.id", submission.Id);
        activity?.SetTag("report.code", submission.ReportCode);
        activity?.SetTag("package.sha256", submission.PackageSha256);
        var started = Stopwatch.GetTimestamp();

        try
        {
            var validator = await validators.GetAsync(submission.TemplateVersionId, submission.PackageSha256, db, blobs, ct);
            ValidationResult result;
            await using (var stream = await blobs.OpenReadAsync(submission.BlobKey, ct))
            {
                result = validator.Validate(stream, ValidationOptions, ct);
            }

            var findings = result.Findings
                .Select(f => new SubmissionFinding(f.Kind.ToString(), f.Severity.ToString(), f.Code, f.Message, f.Line, f.Column, f.Location))
                .ToList();
            submission.Complete(result.IsValid, result.Header.EntityCode, result.Header.PeriodEnd, findings, result.Truncated, time.GetUtcNow());
            await db.SaveChangesAsync(ct);

            var elapsed = Stopwatch.GetElapsedTime(started);
            var verdict = result.IsValid ? "valid" : "invalid";
            var reportTag = new KeyValuePair<string, object?>("report", submission.ReportCode);
            RtmTelemetry.SubmissionsValidated.Add(1, reportTag, new KeyValuePair<string, object?>("verdict", verdict));
            RtmTelemetry.ValidationDuration.Record(elapsed.TotalSeconds, reportTag);
            foreach (var group in result.Findings.GroupBy(f => (f.Kind, f.Severity)))
            {
                RtmTelemetry.ValidationFindings.Add(
                    group.Count(),
                    reportTag,
                    new KeyValuePair<string, object?>("kind", group.Key.Kind.ToString()),
                    new KeyValuePair<string, object?>("severity", group.Key.Severity.ToString()));
            }

            activity?.SetTag("validation.verdict", verdict);
            activity?.SetTag("validation.errors", result.ErrorCount);
            Log.SubmissionValidated(logger, submission.Id, verdict, result.ErrorCount, result.WarningCount,
                result.Statistics.OpenRows, (long)elapsed.TotalMilliseconds, result.Header.EntityCode);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            Log.SubmissionFailed(logger, ex, submission.Id, submission.Attempts);
            RtmTelemetry.SubmissionsFailed.Add(1, new KeyValuePair<string, object?>("report", submission.ReportCode));
            submission.Fail(ex.GetType().Name + ": " + ex.Message, options.Value.MaxAttempts, time.GetUtcNow());
            await db.SaveChangesAsync(CancellationToken.None);
        }

        return true;
    }
}
