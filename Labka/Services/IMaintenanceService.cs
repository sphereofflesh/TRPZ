using Labka.Contracts;

namespace Labka.Services;

public interface IMaintenanceService
{
    Task<MaintenanceOperationResult> SuspendAsync(
        Guid meterId,
        SuspendMeterRequest request,
        CancellationToken cancellationToken = default);

    Task<MaintenanceOperationResult> RestoreAsync(
        Guid meterId,
        RestoreMeterRequest request,
        CancellationToken cancellationToken = default);

    Task<(bool MeterFound, IReadOnlyList<MaintenanceLogDto> Logs)> GetLogsAsync(
        Guid meterId,
        CancellationToken cancellationToken = default);
}
