namespace Rtm.Api.Observability;

/// <summary>Structured, source-generated log events. No submission contents or personal data are logged.</summary>
internal static partial class Log
{
    [LoggerMessage(1000, LogLevel.Information, "Template {ReportCode} {Version} created (basedOn {BasedOn})")]
    public static partial void VersionCreated(ILogger logger, string reportCode, string version, string? basedOn);

    [LoggerMessage(1001, LogLevel.Information, "Design change {Entity} {EntityId} in {ReportCode} {Version} by {User}")]
    public static partial void DesignChanged(ILogger logger, string entity, Guid entityId, string reportCode, string version, string user);

    [LoggerMessage(1002, LogLevel.Warning, "Concurrency conflict on {Path} by {User}")]
    public static partial void ConcurrencyConflict(ILogger logger, string path, string user);

    [LoggerMessage(1100, LogLevel.Information, "Publish of {ReportCode} {Version} succeeded: sha256 {Sha256} in {DurationMs} ms")]
    public static partial void PublishSucceeded(ILogger logger, string reportCode, string version, string sha256, long durationMs);

    [LoggerMessage(1101, LogLevel.Information, "Publish of {ReportCode} {Version} rejected: {IssueCount} design issue(s)")]
    public static partial void PublishRejected(ILogger logger, string reportCode, string version, int issueCount);

    [LoggerMessage(1200, LogLevel.Information, "Submission {SubmissionId} received for {ReportCode} {Version}: {SizeBytes} bytes")]
    public static partial void SubmissionReceived(ILogger logger, Guid submissionId, string reportCode, string version, long sizeBytes);

    [LoggerMessage(1201, LogLevel.Information, "Submission {SubmissionId} validated: {Verdict}, {ErrorCount} error(s), {WarningCount} warning(s), {OpenRows} open rows, {DurationMs} ms, entity {EntityCode}")]
    public static partial void SubmissionValidated(ILogger logger, Guid submissionId, string verdict, int errorCount, int warningCount, long openRows, long durationMs, string? entityCode);

    [LoggerMessage(1202, LogLevel.Error, "Submission {SubmissionId} processing failed (attempt {Attempt})")]
    public static partial void SubmissionFailed(ILogger logger, Exception exception, Guid submissionId, int attempt);

    [LoggerMessage(1300, LogLevel.Error, "Worker loop error")]
    public static partial void WorkerLoopError(ILogger logger, Exception exception);

    [LoggerMessage(1301, LogLevel.Warning, "Queue sampling failed")]
    public static partial void QueueSamplingFailed(ILogger logger, Exception exception);

    [LoggerMessage(1400, LogLevel.Error, "Unhandled exception for {Path}")]
    public static partial void Unhandled(ILogger logger, Exception exception, string path);
}
