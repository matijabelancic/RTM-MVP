using Rtm.Domain.Common;

namespace Rtm.Domain.Templates;

public enum ReportingFrequency
{
    Daily,
    Weekly,
    Monthly,
    Quarterly,
    HalfYearly,
    Yearly,
    AdHoc,
}

/// <summary>
/// Identity of a regulatory report. Not versioned itself: structure lives in <see cref="TemplateVersion"/>.
/// The code is unique across the system (ADR-2).
/// </summary>
public sealed class Report
{
    private Report()
    {
        Code = string.Empty;
        Name = string.Empty;
    }

    public Report(string code, string name, ReportingFrequency frequency)
    {
        Id = Guid.CreateVersion7();
        Code = Codes.Ensure(code, "Report");
        Name = Codes.EnsureName(name, "Report");
        Frequency = frequency;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public Guid Id { get; private set; }

    public string Code { get; private set; }

    public string Name { get; private set; }

    public ReportingFrequency Frequency { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public void Rename(string name) => Name = Codes.EnsureName(name, "Report");

    public void ChangeFrequency(ReportingFrequency frequency) => Frequency = frequency;
}

/// <summary>Major = reporting period or breaking change; Minor = correction within the period (ADR-3).</summary>
public readonly record struct VersionNumber(int Major, int Minor) : IComparable<VersionNumber>
{
    public int CompareTo(VersionNumber other) =>
        Major != other.Major ? Major.CompareTo(other.Major) : Minor.CompareTo(other.Minor);

    public static bool operator <(VersionNumber a, VersionNumber b) => a.CompareTo(b) < 0;

    public static bool operator >(VersionNumber a, VersionNumber b) => a.CompareTo(b) > 0;

    public static bool operator <=(VersionNumber a, VersionNumber b) => a.CompareTo(b) <= 0;

    public static bool operator >=(VersionNumber a, VersionNumber b) => a.CompareTo(b) >= 0;

    public override string ToString() => $"{Major}.{Minor}";

    public static VersionNumber Parse(string text)
    {
        var parts = text.Split('.');
        if (parts.Length != 2 || !int.TryParse(parts[0], out var major) || !int.TryParse(parts[1], out var minor) || major < 0 || minor < 0)
        {
            throw new DomainException($"Version '{text}' is invalid. Use Major.Minor, e.g. 3.0.");
        }

        return new VersionNumber(major, minor);
    }
}

public enum TemplateStatus
{
    Draft,
    Published,
    Retired,
}
