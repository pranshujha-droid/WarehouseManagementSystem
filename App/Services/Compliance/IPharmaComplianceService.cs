using PharmaWms.Application.DTOs;

namespace PharmaWms.Application.Services.Compliance;

public interface IPharmaComplianceService
{
    Task<object> AggregateSerialsAsync(AggregateSerialsRequest req, CancellationToken ct = default);
    Task<object> GetSerialHierarchyAsync(string sgtin, CancellationToken ct = default);
    Task<object> VerifyOrDecommissionSerialAsync(string sgtin, VerifyDecommissionSerialRequest req, CancellationToken ct = default);

    Task<object> RecordTorExposureAsync(Guid batchLotId, RecordTorRequest req, string username, CancellationToken ct = default);
    Task<object> ExecuteBatchRecallAsync(ExecuteRecallRequest req, string username, CancellationToken ct = default);
    Task<object> GetRecallsAsync(CancellationToken ct = default);

    Task<object> RecordDualCustodyAsync(DualCustodyMovementRequest req, string primaryOperator, CancellationToken ct = default);
    Task<object> GetControlledLogsAsync(CancellationToken ct = default);

    Task<object> AssembleVaccineKitAsync(AssembleVaccineKitRequest req, string username, CancellationToken ct = default);
    Task<object> GetVaccineKitsAsync(CancellationToken ct = default);
    Task<object> RunExpiryAndRetestSweepAsync(CancellationToken ct = default);

    Task<object> GetCapasAsync(CancellationToken ct = default);
    Task<object> CreateCapaAsync(CreateCapaRequest req, CancellationToken ct = default);
    Task<object> CloseCapaAsync(Guid capaId, CloseCapaRequest req, string qaUsername, CancellationToken ct = default);
}
