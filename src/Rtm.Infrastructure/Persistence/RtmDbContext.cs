using Microsoft.EntityFrameworkCore;
using Rtm.Domain.Dictionary;
using Rtm.Domain.Submissions;
using Rtm.Domain.Templates;

namespace Rtm.Infrastructure.Persistence;

public sealed class RtmDbContext(DbContextOptions<RtmDbContext> options) : DbContext(options)
{
    /// <summary>Shadow concurrency token mapped to PostgreSQL's xmin system column.</summary>
    public const string RowVersion = "RowVersion";

    public DbSet<Report> Reports => Set<Report>();

    public DbSet<TemplateVersion> TemplateVersions => Set<TemplateVersion>();

    public DbSet<Form> Forms => Set<Form>();

    public DbSet<Table> Tables => Set<Table>();

    public DbSet<ValidationRule> Rules => Set<ValidationRule>();

    public DbSet<CodeList> CodeLists => Set<CodeList>();

    public DbSet<Dimension> Dimensions => Set<Dimension>();

    public DbSet<Metric> Metrics => Set<Metric>();

    public DbSet<PublishedPackage> Packages => Set<PublishedPackage>();

    public DbSet<Submission> Submissions => Set<Submission>();

    /// <summary>Loads a template version with its whole design graph.</summary>
    public IQueryable<TemplateVersion> VersionGraph() =>
        TemplateVersions
            .Include(v => v.Forms).ThenInclude(f => f.Tables)
            .Include(v => v.Rules)
            .AsSplitQuery();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Report>(b =>
        {
            b.ToTable("reports");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.Code).HasMaxLength(64);
            b.HasIndex(x => x.Code).IsUnique(); // ADR-2
            b.Property(x => x.Name).HasMaxLength(500);
            b.Property(x => x.Frequency).HasConversion<string>().HasMaxLength(20);
        });

        modelBuilder.Entity<TemplateVersion>(b =>
        {
            b.ToTable("template_versions");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Ignore(x => x.Number);
            b.Ignore(x => x.IsDraft);
            b.Property(x => x.ReportCode).HasMaxLength(64);
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            b.Property(x => x.ContentHash).HasMaxLength(64);
            b.Property(x => x.PublishedBy).HasMaxLength(200);
            b.HasIndex(x => new { x.ReportId, x.Major, x.Minor }).IsUnique();
            b.HasOne<Report>().WithMany().HasForeignKey(x => x.ReportId).OnDelete(DeleteBehavior.Restrict);
            b.HasMany(x => x.Forms).WithOne().HasForeignKey(f => f.TemplateVersionId).OnDelete(DeleteBehavior.Cascade);
            b.HasMany(x => x.Rules).WithOne().HasForeignKey(r => r.TemplateVersionId).OnDelete(DeleteBehavior.Cascade);
            b.Property<uint>(RowVersion).IsRowVersion();
        });

        modelBuilder.Entity<Form>(b =>
        {
            b.ToTable("forms");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.Code).HasMaxLength(64);
            b.Property(x => x.Name).HasMaxLength(500);
            b.Property(x => x.Fields).HasJsonb();
            b.HasIndex(x => new { x.TemplateVersionId, x.Code }).IsUnique();
            b.HasMany(x => x.Tables).WithOne().HasForeignKey(t => t.FormId).OnDelete(DeleteBehavior.Cascade);
            b.Property<uint>(RowVersion).IsRowVersion(); // ADR-1: optimistic concurrency per form
        });

        modelBuilder.Entity<Table>(b =>
        {
            b.ToTable("form_tables");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.Code).HasMaxLength(64);
            b.Property(x => x.Name).HasMaxLength(500);
            b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(10);
            b.Property(x => x.Layout).HasJsonb();
            b.HasIndex(x => new { x.FormId, x.Code }).IsUnique();
            b.Property<uint>(RowVersion).IsRowVersion(); // ADR-1: optimistic concurrency per table
        });

        modelBuilder.Entity<ValidationRule>(b =>
        {
            b.ToTable("validation_rules");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.Code).HasMaxLength(64);
            b.Property(x => x.Severity).HasConversion<string>().HasMaxLength(10);
            b.Property(x => x.Expression).HasMaxLength(8000);
            b.Property(x => x.Message).HasMaxLength(2000);
            b.HasIndex(x => new { x.TemplateVersionId, x.Code }).IsUnique();
        });

        modelBuilder.Entity<CodeList>(b =>
        {
            b.ToTable("code_lists");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.Code).HasMaxLength(64);
            b.HasIndex(x => x.Code).IsUnique();
            b.Property(x => x.Items).HasJsonb();
            b.Property<uint>(RowVersion).IsRowVersion();
        });

        modelBuilder.Entity<Dimension>(b =>
        {
            b.ToTable("dimensions");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.Code).HasMaxLength(64);
            b.HasIndex(x => x.Code).IsUnique();
            b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(10);
            b.Property(x => x.TypedDataType).HasJsonb();
        });

        modelBuilder.Entity<Metric>(b =>
        {
            b.ToTable("metrics");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.Code).HasMaxLength(64);
            b.HasIndex(x => x.Code).IsUnique();
            b.Property(x => x.DataType).HasJsonb();
        });

        modelBuilder.Entity<PublishedPackage>(b =>
        {
            b.ToTable("published_packages");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.HasIndex(x => x.TemplateVersionId).IsUnique();
            b.HasIndex(x => x.Sha256);
            b.Property(x => x.Sha256).HasMaxLength(64);
            b.Property(x => x.ReportCode).HasMaxLength(64);
        });

        modelBuilder.Entity<Submission>(b =>
        {
            // Explicit snake_case names: the work-queue query (SubmissionQueue) uses raw SQL.
            b.ToTable("submissions");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever().HasColumnName("id");
            b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
            b.Property(x => x.ReceivedAt).HasColumnName("received_at");
            b.Property(x => x.ClaimedAt).HasColumnName("claimed_at");
            b.Property(x => x.ReportCode).HasMaxLength(64);
            b.Property(x => x.PackageSha256).HasMaxLength(64);
            b.Property(x => x.EntityCode).HasMaxLength(64);
            b.Property(x => x.Findings).HasJsonb();
            b.HasIndex(x => new { x.Status, x.ReceivedAt });
            b.HasIndex(x => new { x.ReportCode, x.EntityCode });
        });
    }
}
