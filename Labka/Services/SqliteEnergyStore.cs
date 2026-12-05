using Labka.Contracts;
using Labka.Data;
using Labka.Models;
using Microsoft.EntityFrameworkCore;

namespace Labka.Services;

public class SqliteEnergyStore : IEnergyStore
{
    private static readonly object DbLock = new();
    private readonly EnergyDbContext _db;

    public SqliteEnergyStore(EnergyDbContext db)
    {
        _db = db;
    }

    public IReadOnlyList<Meter> GetAllMeters(string? search = null, string? type = null, MeterStatus? status = null)
    {
        var list = _db.Meters
            .AsNoTracking()
            .ToList();

        IEnumerable<Meter> query = list;

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(m =>
                m.SerialNumber.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                m.Location.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (m.Notes is not null && m.Notes.Contains(term, StringComparison.OrdinalIgnoreCase)));
        }

        if (!string.IsNullOrWhiteSpace(type))
        {
            var t = type.Trim();
            query = query.Where(m => m.Type.Equals(t, StringComparison.OrdinalIgnoreCase));
        }

        if (status.HasValue)
        {
            query = query.Where(m => m.Status == status.Value);
        }

        return query.OrderBy(m => m.SerialNumber).ToList();
    }

    public Meter? GetMeter(Guid id)
    {
        return _db.Meters
            .AsNoTracking()
            .FirstOrDefault(m => m.Id == id);
    }

    public Meter AddMeter(Meter meter)
    {
        lock (DbLock)
        {
            _db.Meters.Add(meter);
            _db.SaveChanges();
            return meter;
        }
    }

    public bool UpdateMeterStatus(Guid id, MeterStatus status)
    {
        lock (DbLock)
        {
            var meter = _db.Meters.FirstOrDefault(m => m.Id == id);
            if (meter is null) return false;

            meter.Status = status;
            _db.SaveChanges();
            return true;
        }
    }

    public IReadOnlyList<MeterReading> GetReadings(Guid meterId, DateTimeOffset? from = null, DateTimeOffset? to = null)
    {
        var query = _db.Readings
            .AsNoTracking()
            .Where(r => r.MeterId == meterId);

        if (from.HasValue)
        {
            var utcFrom = from.Value.ToUniversalTime();
            query = query.Where(r => r.RecordedAt >= utcFrom);
        }

        if (to.HasValue)
        {
            var utcTo = to.Value.ToUniversalTime();
            query = query.Where(r => r.RecordedAt <= utcTo);
        }

        return query
            .OrderBy(r => r.RecordedAt)
            .ToList();
    }

    public MeterReading? GetLastReading(Guid meterId)
    {
        return _db.Readings
            .AsNoTracking()
            .Where(r => r.MeterId == meterId)
            .OrderByDescending(r => r.RecordedAt)
            .FirstOrDefault();
    }

    public AcceptReadingResult AddReading(Guid meterId, DateTimeOffset recordedAt, decimal value)
    {
        lock (DbLock)
        {
            if (!ReadingRules.ValidValue(value))
            {
                return new AcceptReadingResult(false, "invalid_value", "Неприпустиме значення або точність показника.", null);
            }

            var meter = _db.Meters
                .AsNoTracking()
                .FirstOrDefault(m => m.Id == meterId);

            if (meter is null)
            {
                return new AcceptReadingResult(false, "meter_not_found", "Лічильник не знайдено.", null);
            }

            if (meter.Status == MeterStatus.Decommissioned)
            {
                return new AcceptReadingResult(false, "meter_decommissioned", "Лічильник виведено з експлуатації. Внесення показників заблоковано.", null);
            }

            if (meter.Status == MeterStatus.Suspended)
            {
                return new AcceptReadingResult(false, "meter_suspended", "Лічильник призупинено на повірку. Внесення показників тимчасово заблоковано.", null);
            }

            var utcAt = recordedAt.ToUniversalTime();

            var previous = _db.Readings
                .AsNoTracking()
                .Where(r => r.MeterId == meterId)
                .OrderByDescending(r => r.RecordedAt)
                .FirstOrDefault();

            if (previous is not null)
            {
                if (utcAt <= previous.RecordedAt)
                {
                    return new AcceptReadingResult(false, "invalid_date", "Час нового показника повинен бути пізнішим за попередній.", null);
                }

                if (value < previous.Value)
                {
                    return new AcceptReadingResult(false, "lower_value", "Нове значення показника не може бути меншим за попереднє.", null);
                }
            }

            var reading = new MeterReading
            {
                Id = Guid.NewGuid(),
                MeterId = meterId,
                RecordedAt = utcAt,
                Value = value
            };

            _db.Readings.Add(reading);
            _db.SaveChanges();

            var dto = new MeterReadingDto(reading.Id, reading.MeterId, reading.RecordedAt, reading.Value);
            return new AcceptReadingResult(true, null, null, dto);
        }
    }

    public (bool Success, string? ErrorCode, string? Message, ConsumptionDto? Result) CalculateConsumption(
        Guid meterId, DateTimeOffset from, DateTimeOffset to)
    {
        var meter = _db.Meters
            .AsNoTracking()
            .FirstOrDefault(m => m.Id == meterId);

        if (meter is null)
        {
            return (false, "meter_not_found", "Лічильник не знайдено.", null);
        }

        var utcFrom = from.ToUniversalTime();
        var utcTo = to.ToUniversalTime();

        if (utcFrom >= utcTo)
        {
            return (false, "invalid_period", "Початкова дата періоду повинна бути ранішою за кінцеву.", null);
        }

        var periodReadings = _db.Readings
            .AsNoTracking()
            .Where(r => r.MeterId == meterId && r.RecordedAt >= utcFrom && r.RecordedAt <= utcTo)
            .OrderBy(r => r.RecordedAt)
            .ToList();

        if (periodReadings.Count < 2)
        {
            return (false, "boundary_reading_not_found", "Для обраного періоду недостатньо показників для розрахунку (потрібно щонайменше 2 показники).", null);
        }

        var startReading = periodReadings.First();
        var endReading = periodReadings.Last();

        var rawDiff = endReading.Value - startReading.Value;
        var consumption = rawDiff * meter.Coefficient;

        var dto = new ConsumptionDto(
            meter.Id,
            meter.SerialNumber,
            startReading.RecordedAt,
            endReading.RecordedAt,
            startReading.Value,
            endReading.Value,
            consumption,
            meter.Coefficient
        );

        return (true, null, null, dto);
    }

    public void Reset()
    {
        lock (DbLock)
        {
            _db.MaintenanceLogs.RemoveRange(_db.MaintenanceLogs);
            _db.Readings.RemoveRange(_db.Readings);
            _db.Meters.RemoveRange(_db.Meters);
            _db.SaveChanges();

            _db.Meters.Add(new Meter
            {
                Id = EnergyDbContext.DefaultMeterId,
                SerialNumber = "EL-2026-001",
                Type = "Електроенергія",
                Location = "вул. Шевченка, 10, кв. 1",
                Status = MeterStatus.Active,
                InstalledAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
                Coefficient = 1.0m,
                Notes = "Базовий лічильник вводу №1"
            });
            _db.SaveChanges();
        }
    }
}
