namespace Rtm.Domain.Submissions;

/// <summary>
/// Index row for an immutable published package. The bytes live in object storage under content-addressed keys.
/// Promoted between environments by hash (ADR-8); never regenerated.
/// </summary>
public sealed class PublishedPackage
{
    private PublishedPackage()
    {
        ReportCode = string.Empty;
        Sha256 = string.Empty;
        DefinitionBlobKey = string.Empty;
        XsdBlobKey = string.Empty;
        PublishedBy = string.Empty;
    }

    public PublishedPackage(
        Guid templateVersionId, string reportCode, int major, int minor, string sha256,
        string definitionBlobKey, long definitionSize, string xsdBlobKey, long xsdSize, string publishedBy, DateTimeOffset publishedAt)
    {
        Id = Guid.CreateVersion7();
        TemplateVersionId = templateVersionId;
        ReportCode = reportCode;
        Major = major;
        Minor = minor;
        Sha256 = sha256;
        DefinitionBlobKey = definitionBlobKey;
        DefinitionSize = definitionSize;
        XsdBlobKey = xsdBlobKey;
        XsdSize = xsdSize;
        PublishedBy = publishedBy;
        PublishedAt = publishedAt;
    }

    public Guid Id { get; private set; }

    public Guid TemplateVersionId { get; private set; }

    public string ReportCode { get; private set; }

    public int Major { get; private set; }

    public int Minor { get; private set; }

    public string Sha256 { get; private set; }

    public string DefinitionBlobKey { get; private set; }

    public long DefinitionSize { get; private set; }

    public string XsdBlobKey { get; private set; }

    public long XsdSize { get; private set; }

    public string PublishedBy { get; private set; }

    public DateTimeOffset PublishedAt { get; private set; }

    public static string KeyFor(string reportCode, int major, int minor, string sha256, string file) =>
        $"packages/{reportCode}/{major}.{minor}/{sha256}/{file}";
}
