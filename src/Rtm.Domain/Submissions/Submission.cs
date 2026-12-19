using Rtm.Domain.Common;

namespace Rtm.Domain.Submissions;

public enum SubmissionStatus
{
    /// <summary>Stored, waiting for a worker.</summary>
    Received,

    /// <summary>Claimed by a worker (lease).</summary>
    Validating,

    Valid,

    Invalid,

    /// <summary>Processing failed technically after all retries (not the same as Invalid).</summary>
    Failed,
}

/// <summary>A submitted report file and its validation outcome. The raw XML is immutable in object storage.</summary>
public sealed class Submission
{
    private Submission()
    {
        ReportCode = string.Empty;
        PackageSha256 = string.Empty;
        BlobKey = string.Empty;
    }

    public Submission(Guid templateVersionId, string reportCode, string packageSha256, string? submittedBy, string? traceParent, DateTimeOffset receivedAt)
    {
        Id = Guid.CreateVersion7();
        TemplateVersionId = templateVersionId;
        ReportCode = reportCode;
        PackageSha256 = packageSha256;
        SubmittedBy = submittedBy;
        TraceParent = traceParent;
        Status = SubmissionStatus.Received;
        ReceivedAt = receivedAt;
        BlobKey = KeyFor(reportCode, Id, receivedAt);
    }

    /// <summary>Records the stored size once the upload has been written to object storage.</summary>
    public void RecordSize(long sizeBytes)
    {
        if (sizeBytes <= 0)
        {
            throw new DomainException("A submission must not be empty.");
        }

        SizeBytes = sizeBytes;
    }

    public Guid Id { get; private set; }

    public Guid TemplateVersionId { get; private set; }

    public string ReportCode { get; private set; }

    public string PackageSha256 { get; private set; }

    public string BlobKey { get; private set; }

    public long SizeBytes { get; private set; }

    public string? SubmittedBy { get; private set; }

    /// <summary>W3C trace context of the upload, so the worker continues the same trace.</summary>
    public string? TraceParent { get; private set; }

    public SubmissionStatus Status { get; private set; }

    public DateTimeOffset ReceivedAt { get; private set; }

    public DateTimeOffset? ClaimedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public int Attempts { get; private set; }

    public string? EntityCode { get; private set; }

    public DateOnly? PeriodEnd { get; private set; }

    public int ErrorCount { get; private set; }

    public int WarningCount { get; private set; }

    public bool Truncated { get; private set; }

    public string? FailureReason { get; private set; }

    public List<SubmissionFinding> Findings { get; private set; } = [];

    public static string KeyFor(string reportCode, Guid id, DateTimeOffset receivedAt) =>
        $"submissions/{reportCode}/{receivedAt:yyyy/MM/dd}/{id}.xml";

    public void Claim(DateTimeOffset now)
    {
        if (Status is not (SubmissionStatus.Received or SubmissionStatus.Validating))
        {
            throw new DomainException($"Submission {Id} is {Status} and cannot be claimed.");
        }

        Status = SubmissionStatus.Validating;
        ClaimedAt = now;
        Attempts++;
    }

    public void Complete(bool valid, string? entityCode, DateOnly? periodEnd, IReadOnlyList<SubmissionFinding> findings, bool truncated, DateTimeOffset now)
    {
        Status = valid ? SubmissionStatus.Valid : SubmissionStatus.Invalid;
        EntityCode = entityCode;
        PeriodEnd = periodEnd;
        Findings = [.. findings];
        ErrorCount = findings.Count(f => f.Severity == "Error");
        WarningCount = findings.Count(f => f.Severity == "Warning");
        Truncated = truncated;
        CompletedAt = now;
        FailureReason = null;
    }

    /// <summary>A technical failure: retried until <paramref name="maxAttempts"/>, then Failed.</summary>
    public void Fail(string reason, int maxAttempts, DateTimeOffset now)
    {
        FailureReason = reason;
        if (Attempts >= maxAttempts)
        {
            Status = SubmissionStatus.Failed;
            CompletedAt = now;
        }
        else
        {
            Status = SubmissionStatus.Received;
            ClaimedAt = null;
        }
    }
}

/// <summary>A stored finding (plain values, independent of the validation library).</summary>
public sealed record SubmissionFinding(
    string Kind, string Severity, string Code, string Message, int? Line, int? Column, string? Location);
