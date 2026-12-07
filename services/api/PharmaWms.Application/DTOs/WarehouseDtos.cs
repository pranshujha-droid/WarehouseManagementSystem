using PharmaWms.Domain.Enums;

namespace PharmaWms.Application.DTOs;

public record MaterialDto(
    Guid Id,
    string Sku,
    string Name,
    string? GenericName,
    MaterialType Type,
    StorageCondition RequiredStorage,
    string UnitOfMeasure,
    decimal MinStockLevel,
    decimal ReorderPoint,
    int ShelfLifeDays,
    bool RequiresCoa,
    bool IsControlledSubstance);

public record CreateMaterialRequest(
    string Sku,
    string Name,
    string? GenericName,
    MaterialType Type,
    StorageCondition RequiredStorage,
    string UnitOfMeasure,
    decimal MinStockLevel,
    decimal ReorderPoint,
    int ShelfLifeDays,
    bool RequiresCoa = true,
    bool IsControlledSubstance = false);

public record BatchLotDto(
    Guid Id,
    string BatchNumber,
    string? SupplierLotNumber,
    Guid MaterialId,
    string MaterialSku,
    string MaterialName,
    Guid? StorageBinId,
    string? BinCode,
    string? ZoneName,
    decimal InitialQuantity,
    decimal AvailableQuantity,
    decimal ReservedQuantity,
    string UnitOfMeasure,
    BatchStatus Status,
    DateTime ManufacturedDateUtc,
    DateTime ExpiryDateUtc,
    string? CoaReference);

public record ReceiveGrnLineRequest(
    Guid MaterialId,
    string SupplierLotNumber,
    decimal ReceivedQuantity,
    DateTime ManufacturedDateUtc,
    DateTime ExpiryDateUtc,
    string? CoaDocumentUrl,
    Guid? QuarantineBinId);

public record ReceiveGrnRequest(
    string SupplierName,
    string PurchaseOrderNumber,
    string? CarrierName,
    string? PackingSlipNumber,
    string? Notes,
    List<ReceiveGrnLineRequest> Lines);

public record QaDispositionRequest(
    DispositionAction Action,
    string Notes,
    Guid? TargetBinId,
    ESignatureVerificationDto ESignature);

public record CreatePickOrderLineRequest(Guid MaterialId, decimal RequestedQuantity);

public record CreatePickOrderRequest(
    string ProductionBatchRef,
    string Destination,
    DateTime? RequiredByUtc,
    List<CreatePickOrderLineRequest> Lines);

public record FefoAllocationSuggestion(
    Guid BatchId,
    string BatchNumber,
    string? BinCode,
    DateTime ExpiryDateUtc,
    decimal AllocatedQuantity);

public record RecordTemperatureRequest(
    Guid ZoneId,
    string SensorId,
    decimal TemperatureCelsius,
    decimal? HumidityPercent);

public record DashboardSummaryDto(
    int TotalMaterials,
    int TotalActiveBatches,
    int QuarantineBatches,
    int ExpiringWithin30Days,
    int OpenExcursionAlerts,
    int PendingPickOrders);
