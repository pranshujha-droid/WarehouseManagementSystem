using PharmaWms.Domain.Enums;

namespace PharmaWms.Application.DTOs;

public sealed record ScanRequest(
    string Code,
    ScanType ScanType = ScanType.Barcode,
    ScanAction Action = ScanAction.Lookup,
    string? ReaderDeviceId = null,
    Guid? TargetBinId = null,
    Guid? TargetOrderId = null,
    decimal? Quantity = null);

public sealed record RfidBulkScanRequest(
    IReadOnlyList<string> EpcCodes,
    string? ReaderDeviceId = null,
    string? ZoneCode = null);

public sealed record ExecutePutawayRequest(
    Guid BatchLotId,
    Guid TargetBinId,
    string? Notes = null);

public sealed record BinTransferRequest(
    Guid BatchLotId,
    Guid TargetBinId,
    decimal Quantity,
    string? Reason = null);

public sealed record CreateShipmentRequest(
    string CustomerName,
    string ShipToAddress,
    string CarrierName,
    string? SalesOrderRef,
    Guid? PickOrderId,
    IReadOnlyList<ShipmentLineRequest> Lines,
    string? Notes = null);

public sealed record ShipmentLineRequest(Guid BatchLotId, decimal Quantity);

public sealed record DispatchShipmentRequest(string? TrackingNumber, bool SyncToSap = true);

public sealed record CreateReturnOrderRequest(
    ReturnType ReturnType,
    string PartyName,
    string? OriginalOrderRef,
    ReturnCondition Condition,
    string Reason,
    IReadOnlyList<ReturnOrderLineRequest> Lines);

public sealed record ReturnOrderLineRequest(
    Guid MaterialId,
    Guid? BatchLotId,
    string? ReturnedBatchNumber,
    decimal Quantity);

public sealed record DispositionReturnRequest(
    ReturnStatus TargetStatus,
    Guid? RestockBinId,
    string? Notes = null,
    bool SyncToSap = true,
    ESignatureVerificationDto? ESignature = null);
