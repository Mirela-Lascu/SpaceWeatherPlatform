using Microsoft.EntityFrameworkCore;
using Observation.Core;
using SpaceWeather.Messaging;

namespace Observation.Api.Persistence;

/// <summary>The database of this service. The keys make it impossible to store a measurement twice.</summary>
public sealed class ObservationDbContext(DbContextOptions<ObservationDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.AddMessagingTables();

        modelBuilder.Entity<KpReading>(table =>
        {
            table.ToTable("kp_readings");
            table.HasKey(reading => reading.Time);
            table.Property(reading => reading.Time).HasColumnName("time");
            table.Property(reading => reading.Kp).HasColumnName("kp");
        });

        modelBuilder.Entity<KpForecastEntry>(table =>
        {
            table.ToTable("kp_forecast");
            table.HasKey(entry => entry.Time);
            table.Property(entry => entry.Time).HasColumnName("time");
            table.Property(entry => entry.Kp).HasColumnName("kp");
            table.Property(entry => entry.Status).HasColumnName("status").HasConversion<string>();
        });

        modelBuilder.Entity<SolarWindSample>(table =>
        {
            table.ToTable("solar_wind");
            table.HasKey(sample => sample.Time);
            table.Property(sample => sample.Time).HasColumnName("time");
            table.Property(sample => sample.Bz).HasColumnName("bz");
            table.Property(sample => sample.Bt).HasColumnName("bt");
            table.Property(sample => sample.Speed).HasColumnName("speed");
            table.Property(sample => sample.Density).HasColumnName("density");
        });

        modelBuilder.Entity<NoaaAlert>(table =>
        {
            table.ToTable("noaa_alerts");
            table.HasKey(alert => new { alert.IssuedAt, alert.ProductId });
            table.Property(alert => alert.IssuedAt).HasColumnName("issued_at");
            table.Property(alert => alert.ProductId).HasColumnName("product_id");
            table.Property(alert => alert.ValidUntil).HasColumnName("valid_until");
            table.Property(alert => alert.Message).HasColumnName("message");
        });
    }
}
