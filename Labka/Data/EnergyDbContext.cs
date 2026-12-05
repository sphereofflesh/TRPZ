using System.Globalization;
using Labka.Models;
using Microsoft.EntityFrameworkCore;

namespace Labka.Data;

public sealed class EnergyDbContext : DbContext
{
    public static readonly Guid DefaultMeterId = Guid.Parse("11111111-1111-4111-8111-111111111111");

    public EnergyDbContext(DbContextOptions<EnergyDbContext> options)
        : base(options)
    {
    }

    public DbSet<Meter> Meters => Set<Meter>();
    public DbSet<MeterReading> Readings => Set<MeterReading>();
    public DbSet<MaintenanceLog> MaintenanceLogs => Set<MaintenanceLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Meter>(entity =>
        {
            entity.ToTable("Meters");

            entity.HasKey(m => m.Id);

            entity.Property(m => m.SerialNumber)
                .IsRequired()
                .HasMaxLength(64);

            entity.Property(m => m.Type)
                .IsRequired()
                .HasMaxLength(64);

            entity.Property(m => m.Location)
                .IsRequired()
                .HasMaxLength(256);

            entity.Property(m => m.Status)
                .HasConversion<string>()
                .IsRequired()
                .HasMaxLength(32);

            entity.Property(m => m.InstalledAt)
                .HasConversion(
                    v => v.UtcDateTime.Ticks,
                    v => new DateTimeOffset(new DateTime(v, DateTimeKind.Utc)))
                .IsRequired();

            entity.Property(m => m.Coefficient)
                .HasConversion(
                    v => v.ToString(CultureInfo.InvariantCulture),
                    v => decimal.Parse(v, CultureInfo.InvariantCulture))
                .IsRequired();

            entity.Property(m => m.Notes)
                .HasMaxLength(500);

            entity.HasData(new Meter
            {
                Id = DefaultMeterId,
                SerialNumber = "EL-2026-001",
                Type = "Електроенергія",
                Location = "вул. Шевченка, 10, кв. 1",
                Status = MeterStatus.Active,
                InstalledAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
                Coefficient = 1.0m,
                Notes = "Базовий лічильник вводу №1"
            });
        });

        modelBuilder.Entity<MeterReading>(entity =>
        {
            entity.ToTable("MeterReadings");

            entity.HasKey(r => r.Id);

            entity.HasOne<Meter>()
                .WithMany()
                .HasForeignKey(r => r.MeterId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(r => new { r.MeterId, r.RecordedAt })
                .IsUnique();

            entity.Property(r => r.RecordedAt)
                .HasConversion(
                    v => v.UtcDateTime.Ticks,
                    v => new DateTimeOffset(new DateTime(v, DateTimeKind.Utc)))
                .IsRequired();

            entity.Property(r => r.Value)
                .HasConversion(
                    v => v.ToString(CultureInfo.InvariantCulture),
                    v => decimal.Parse(v, CultureInfo.InvariantCulture))
                .IsRequired();
        });

        modelBuilder.Entity<MaintenanceLog>(entity =>
        {
            entity.ToTable("MaintenanceLogs");

            entity.HasKey(l => l.Id);

            entity.HasOne<Meter>()
                .WithMany()
                .HasForeignKey(l => l.MeterId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            entity.Property(l => l.Action)
                .IsRequired()
                .HasMaxLength(32);

            entity.Property(l => l.ActNumber)
                .IsRequired()
                .HasMaxLength(32);

            entity.Property(l => l.Reason)
                .IsRequired()
                .HasMaxLength(250);

            entity.Property(l => l.Warning)
                .HasMaxLength(300);

            entity.Property(l => l.PerformedAt)
                .HasConversion(
                    v => v.UtcDateTime.Ticks,
                    v => new DateTimeOffset(new DateTime(v, DateTimeKind.Utc)))
                .IsRequired();
        });
    }
}
