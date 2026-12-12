using Labka.Contracts;
using Labka.Data;
using Labka.Models;
using Microsoft.EntityFrameworkCore;

namespace Labka.Services;

public sealed class MaintenanceService : IMaintenanceService
{
    private readonly EnergyDbContext _db;

    public MaintenanceService(EnergyDbContext db)
    {
        _db = db;
    }

    public async Task<MaintenanceOperationResult> SuspendAsync(
        Guid meterId,
        SuspendMeterRequest request,
        CancellationToken cancellationToken = default)
    {
        var meter = await _db.Meters.FirstOrDefaultAsync(m => m.Id == meterId, cancellationToken);
        if (meter is null)
        {
            return new MaintenanceOperationResult(false, "meter_not_found", "Лічильник не знайдено.", null, null, null);
        }

        var evaluation = MeterLifecycleRules.EvaluateSuspend(
            meter.Status,
            request.ActNumber,
            request.Reason,
            request.PlannedDays);

        if (!evaluation.Allowed)
        {
            return new MaintenanceOperationResult(false, evaluation.ErrorCode, evaluation.ErrorMessage, null, null, null);
        }

        meter.Status = MeterStatus.Suspended;

        var log = new MaintenanceLog
        {
            Id = Guid.NewGuid(),
            MeterId = meter.Id,
            Action = "Suspend",
            ActNumber = request.ActNumber.Trim(),
            Reason = request.Reason.Trim(),
            PlannedDays = request.PlannedDays,
            Warning = evaluation.Warning,
            PerformedAt = DateTimeOffset.UtcNow
        };

        _db.MaintenanceLogs.Add(log);
        await _db.SaveChangesAsync(cancellationToken);

        return new MaintenanceOperationResult(
            true,
            null,
            null,
            evaluation.Warning,
            MapMeter(meter),
            MapLog(log));
    }

    public async Task<MaintenanceOperationResult> RestoreAsync(
        Guid meterId,
        RestoreMeterRequest request,
        CancellationToken cancellationToken = default)
    {
        var meter = await _db.Meters.FirstOrDefaultAsync(m => m.Id == meterId, cancellationToken);
        if (meter is null)
        {
            return new MaintenanceOperationResult(false, "meter_not_found", "Лічильник не знайдено.", null, null, null);
        }

        var evaluation = MeterLifecycleRules.EvaluateRestore(
            meter.Status,
            request.ActNumber,
            request.Reason);

        if (!evaluation.Allowed)
        {
            return new MaintenanceOperationResult(false, evaluation.ErrorCode, evaluation.ErrorMessage, null, null, null);
        }

        meter.Status = MeterStatus.Active;

        var log = new MaintenanceLog
        {
            Id = Guid.NewGuid(),
            MeterId = meter.Id,
            Action = "Restore",
            ActNumber = request.ActNumber.Trim(),
            Reason = request.Reason.Trim(),
            PlannedDays = null,
            Warning = null,
            PerformedAt = DateTimeOffset.UtcNow
        };

        _db.MaintenanceLogs.Add(log);
        await _db.SaveChangesAsync(cancellationToken);

        return new MaintenanceOperationResult(
            true,
            null,
            null,
            null,
            MapMeter(meter),
            MapLog(log));
    }

    public async Task<(bool MeterFound, IReadOnlyList<MaintenanceLogDto> Logs)> GetLogsAsync(
        Guid meterId,
        CancellationToken cancellationToken = default)
    {
        var exists = await _db.Meters
            .AsNoTracking()
            .AnyAsync(m => m.Id == meterId, cancellationToken);

        if (!exists)
        {
            return (false, Array.Empty<MaintenanceLogDto>());
        }

        var logs = await _db.MaintenanceLogs
            .AsNoTracking()
            .Where(l => l.MeterId == meterId)
            .OrderBy(l => l.PerformedAt)
            .ToListAsync(cancellationToken);

        return (true, logs.Select(MapLog).ToList());
    }

    private static MeterDto MapMeter(Meter m) => new(
        m.Id,
        m.SerialNumber,
        m.Type,
        m.Location,
        m.Status.ToString(),
        m.InstalledAt,
        m.Coefficient,
        m.Notes);

    private static MaintenanceLogDto MapLog(MaintenanceLog l) => new(
        l.Id,
        l.MeterId,
        l.Action,
        l.ActNumber,
        l.Reason,
        l.PlannedDays,
        l.Warning,
        l.PerformedAt);
}
