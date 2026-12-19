namespace Rtm.Domain.Common;

/// <summary>A domain invariant was violated. The API maps this to HTTP 422.</summary>
public class DomainException : Exception
{
    public DomainException(string message) : base(message) { }

    public DomainException(string message, IReadOnlyList<string> details) : base(message) => Details = details;

    public IReadOnlyList<string> Details { get; } = [];
}

/// <summary>A design problem found when checking a template version, e.g. before publishing.</summary>
/// <param name="Path">Where the problem is, e.g. <c>MOD_IFP/T_PASIVA/R0010C0020</c>.</param>
/// <param name="Message">Human-readable description.</param>
public sealed record DesignIssue(string Path, string Message)
{
    public override string ToString() => $"{Path}: {Message}";
}
