using PharmaWms.Application.DTOs;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Application.Services.Operations;

public sealed record UomBreakdown(int Cases, int InnerPacks, decimal LooseUnits);

public interface IWarehouseOperationsService
{
    Task<object> AllocateWithRulesAsync(AllocateWithRulesRequest req, CancellationToken ct = default);
    Task<object> GetWavesAsync(CancellationToken ct = default);
    Task<object> CreateWaveAsync(CreateWaveRequest req, CancellationToken ct = default);
    Task<object> ReleaseWaveAsync(Guid waveId, CancellationToken ct = default);

    Task<object> GetReplenishmentsAsync(CancellationToken ct = default);
    Task<object> CreateReplenishmentAsync(CreateReplenishmentRequest req, CancellationToken ct = default);
    Task<object> CompleteReplenishmentAsync(Guid taskId, CancellationToken ct = default);

    Task<object> TraceBatchGenealogyAsync(Guid batchLotId, CancellationToken ct = default);
    UomBreakdown BreakdownUom(decimal totalUnits, decimal unitsPerCase, decimal unitsPerInnerPack);

    Task<object> GetClientsAsync(CancellationToken ct = default);
    Task<object> CreateClientAsync(CreateClientTenantRequest req, CancellationToken ct = default);
    Task<object> RecordClientChargeAsync(RecordClientChargeRequest req, CancellationToken ct = default);

    Task<object> GetChannelReservationsAsync(CancellationToken ct = default);
    Task<object> CreateChannelReservationAsync(CreateChannelReservationRequest req, CancellationToken ct = default);
    Task<object> GradeReturnAsync(Guid returnOrderId, GradeReturnRequest req, CancellationToken ct = default);
}
