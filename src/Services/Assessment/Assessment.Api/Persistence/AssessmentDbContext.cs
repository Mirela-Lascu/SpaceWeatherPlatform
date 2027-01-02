using System.Text.Json;
using System.Text.Json.Serialization;
using Assessment.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using SpaceWeather.Messaging;

namespace Assessment.Api.Persistence;

/// <summary>The database of this service.</summary>
public sealed class AssessmentDbContext(DbContextOptions<AssessmentDbContext> options) : DbContext(options)
{
    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.AddMessagingTables();

        modelBuilder.Entity<StormWarning>(table =>
        {
            table.ToTable("warnings");
            table.HasKey(warning => warning.Id);
            table.HasIndex(warning => warning.IssuedAt);
            table.HasIndex(warning => warning.ValidUntil);
            table.Property(warning => warning.Id).HasColumnName("id").ValueGeneratedNever();
            table.Property(warning => warning.Kind).HasColumnName("kind").HasConversion<string>();
            table.Property(warning => warning.Level).HasColumnName("level").HasConversion<string>();
            table.Property(warning => warning.Reason).HasColumnName("reason");
            table.Property(warning => warning.IssuedAt).HasColumnName("issued_at");
            table.Property(warning => warning.ValidUntil).HasColumnName("valid_until");
            table.Property(warning => warning.IsDrill).HasColumnName("is_drill");
        });

        modelBuilder.Entity<StormAssessment>(table =>
        {
            table.ToTable("assessments");
            table.HasKey(assessment => assessment.Id);
            table.HasIndex(assessment => assessment.AssessedAt);
            table.Property(assessment => assessment.Id).HasColumnName("id").ValueGeneratedNever();
            table.Property(assessment => assessment.AssessedAt).HasColumnName("assessed_at");
            table.Ignore(assessment => assessment.CurrentLevel);

            // The findings are always read together with their assessment, so they are one JSON column.
            table.Property(assessment => assessment.Findings).HasColumnName("findings").HasColumnType("jsonb")
                .HasConversion(
                    findings => JsonSerializer.Serialize(findings, Json),
                    text => JsonSerializer.Deserialize<List<StormFinding>>(text, Json)!,
                    new ValueComparer<IReadOnlyList<StormFinding>>(
                        (left, right) => left!.SequenceEqual(right!),
                        findings => findings.Aggregate(0, HashCode.Combine),
                        findings => findings.ToList()));
        });
    }
}
