using PharmaWms.Application.Common.Exceptions;
using PharmaWms.Domain.Common;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Domain.Entities;

public class Material : AuditableEntity
{
    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? GenericName { get; set; }
    public MaterialType Type { get; set; }
    public StorageCondition RequiredStorage { get; set; }
    public string UnitOfMeasure { get; set; } = "KG";
    public decimal MinStockLevel { get; set; }
    public decimal ReorderPoint { get; set; }
    public int ShelfLifeDays { get; set; } = 365;
    public bool RequiresCoa { get; set; } = true;
    public bool IsControlledSubstance { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Barcode { get; set; } // GTIN / EAN-13 / UPC
    public string? SapMaterialNumber { get; set; }
    public decimal UnitsPerCase { get; set; } = 24m;
    public decimal UnitsPerInnerPack { get; set; } = 6m;

    public ICollection<BatchLot> Batches { get; set; } = new List<BatchLot>();
}

public class StorageZone : AuditableEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public ZoneType ZoneType { get; set; }
    public StorageCondition StorageCondition { get; set; }
    public decimal MinTempCelsius { get; set; } = 15m;
    public decimal MaxTempCelsius { get; set; } = 25m;
    public decimal? MaxHumidityPercent { get; set; } = 60m;
    public bool IsActive { get; set; } = true;

    public ICollection<StorageBin> Bins { get; set; } = new List<StorageBin>();
    public ICollection<TemperatureLog> TemperatureLogs { get; set; } = new List<TemperatureLog>();
}

public class StorageBin : AuditableEntity
{
    public Guid ZoneId { get; set; }
    public StorageZone Zone { get; set; } = null!;
    public string BinCode { get; set; } = string.Empty; // e.g., Z1-A01-R02-B03
    public string Aisle { get; set; } = string.Empty;
    public string Rack { get; set; } = string.Empty;
    public string Level { get; set; } = string.Empty;
    public decimal MaxCapacityKg { get; set; } = 1000m;
    public decimal CurrentLoadKg { get; set; }
    public bool IsLocked { get; set; }
    public string? Barcode { get; set; }
    public string? RfidTagId { get; set; }

    public ICollection<BatchLot> Batches { get; set; } = new List<BatchLot>();

    public decimal RemainingCapacityKg => Math.Max(0m, MaxCapacityKg - CurrentLoadKg);
    public bool HasCapacityFor(decimal quantityKg) => !IsLocked && RemainingCapacityKg >= quantityKg;

    public void AllocateLoad(decimal quantityKg)
    {
        CurrentLoadKg += quantityKg;
    }

    public void ReleaseLoad(decimal quantityKg)
    {
        CurrentLoadKg = Math.Max(0m, CurrentLoadKg - quantityKg);
    }
}

public class GoodsReceiptNote : AuditableEntity
{
    public string GrnNumber { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public string PurchaseOrderNumber { get; set; } = string.Empty;
    public string? CarrierName { get; set; }
    public string? PackingSlipNumber { get; set; }
    public DateTime ReceivedAtUtc { get; set; } = DateTime.UtcNow;
    public GrnStatus Status { get; set; } = GrnStatus.ReceivedInQuarantine;
    public string? Notes { get; set; }

    public ICollection<GoodsReceiptLine> Lines { get; set; } = new List<GoodsReceiptLine>();
}

public class GoodsReceiptLine : AuditableEntity
{
    public Guid GrnId { get; set; }
    public GoodsReceiptNote Grn { get; set; } = null!;
    public Guid MaterialId { get; set; }
    public Material Material { get; set; } = null!;
    public string SupplierLotNumber { get; set; } = string.Empty;
    public decimal ReceivedQuantity { get; set; }
    public string UnitOfMeasure { get; set; } = "KG";
    public DateTime ManufacturedDateUtc { get; set; }
    public DateTime ExpiryDateUtc { get; set; }
    public string? CoaDocumentUrl { get; set; }
    public Guid? CreatedBatchId { get; set; }
}

public class BatchLot : AuditableEntity
{
    public string BatchNumber { get; set; } = string.Empty;
    public string? SupplierLotNumber { get; set; }
    public Guid MaterialId { get; set; }
    public Material Material { get; set; } = null!;
    public Guid? StorageBinId { get; set; }
    public StorageBin? StorageBin { get; set; }
    public Guid? GrnId { get; set; }

    public decimal InitialQuantity { get; set; }
    public decimal AvailableQuantity { get; set; }
    public decimal ReservedQuantity { get; set; }
    public string UnitOfMeasure { get; set; } = "KG";

    public BatchStatus Status { get; set; } = BatchStatus.Quarantine;
    public DateTime ManufacturedDateUtc { get; set; }
    public DateTime ExpiryDateUtc { get; set; }
    public DateTime? RetestDateUtc { get; set; }
    public string? CoaReference { get; set; }
    public string? QaDispositionNotes { get; set; }
    public Guid? LastESignatureId { get; set; }
    public string? Barcode { get; set; } // GS1-128 / QR
    public string? RfidEpc { get; set; } // EPC-96 RFID tag
    public decimal Mrp { get; set; } = 100m;
    public Guid? ClientTenantId { get; set; }
    public ClientTenant? ClientTenant { get; set; }
    public VvmStage VvmStage { get; set; } = VvmStage.Stage1_Good;
    public decimal MaxTorMinutes { get; set; } = 720m; // 12h default cumulative thaw/out-of-fridge limit
    public decimal AccumulatedTorMinutes { get; set; }

    public ICollection<InventoryMovement> Movements { get; set; } = new List<InventoryMovement>();

    public bool RecordTorExposure(decimal minutes, VvmStage? updatedVvmStage = null)
    {
        AccumulatedTorMinutes += Math.Max(0m, minutes);
        if (updatedVvmStage.HasValue && updatedVvmStage.Value > VvmStage)
            VvmStage = updatedVvmStage.Value;

        var breached = AccumulatedTorMinutes >= MaxTorMinutes ||
                       VvmStage >= VvmStage.Stage3_DiscardPoint;
        if (breached && Status == BatchStatus.Approved)
        {
            Status = BatchStatus.OnHold;
            QaDispositionNotes = $"Auto-held: TOR {AccumulatedTorMinutes:0.#}/{MaxTorMinutes:0.#} min, VVM {VvmStage}";
        }
        return breached;
    }

    public void Allocate(decimal quantity)
    {
        if (quantity <= 0)
            throw new DomainException("Allocation quantity must be positive.", "INVALID_QUANTITY");
        if (Status != BatchStatus.Approved)
            throw new DomainException($"Batch {BatchNumber} is {Status} and cannot be allocated.", "BATCH_NOT_APPROVED");
        if (ExpiryDateUtc <= DateTime.UtcNow)
            throw new DomainException($"Batch {BatchNumber} is expired.", "BATCH_EXPIRED");
        if (AvailableQuantity < quantity)
            throw new DomainException($"Insufficient available quantity in {BatchNumber}.", "INSUFFICIENT_QUANTITY");

        AvailableQuantity -= quantity;
        ReservedQuantity += quantity;
    }

    public void ConsumeReserved(decimal quantity)
    {
        if (quantity <= 0)
            throw new DomainException("Issued quantity must be positive.", "INVALID_QUANTITY");
        if (Status != BatchStatus.Approved)
            throw new DomainException($"Batch {BatchNumber} is {Status} and cannot be issued.", "BATCH_NOT_APPROVED");
        if (ReservedQuantity < quantity)
            throw new DomainException($"Reserved quantity in {BatchNumber} is less than {quantity}.", "INSUFFICIENT_RESERVED");

        ReservedQuantity -= quantity;
        if (AvailableQuantity <= 0 && ReservedQuantity <= 0)
            Status = BatchStatus.Exhausted;
    }

    public void ApplyQaDisposition(DispositionAction action, string notes, Guid eSignatureId)
    {
        var targetStatus = action switch
        {
            DispositionAction.ReleaseToApproved => BatchStatus.Approved,
            DispositionAction.PlaceOnHold => BatchStatus.OnHold,
            DispositionAction.Reject => BatchStatus.Rejected,
            _ => throw new DomainException("Unsupported disposition action.")
        };

        if (targetStatus == BatchStatus.Approved)
        {
            if (Status is BatchStatus.Rejected or BatchStatus.Exhausted or BatchStatus.Expired)
                throw new DomainException($"Cannot release batch {BatchNumber} from {Status} to Approved.", "INVALID_STATUS_TRANSITION");
            if (ExpiryDateUtc <= DateTime.UtcNow)
                throw new DomainException($"Cannot release expired batch {BatchNumber} (expired {ExpiryDateUtc:yyyy-MM-dd}).", "BATCH_EXPIRED");
        }

        Status = targetStatus;
        QaDispositionNotes = notes.Trim();
        LastESignatureId = eSignatureId;
    }
}

public class InventoryMovement : BaseEntity
{
    public Guid BatchLotId { get; set; }
    public BatchLot BatchLot { get; set; } = null!;
    public MovementType MovementType { get; set; }
    public Guid? FromBinId { get; set; }
    public Guid? ToBinId { get; set; }
    public decimal Quantity { get; set; }
    public string UnitOfMeasure { get; set; } = "KG";
    public string? ReferenceNumber { get; set; } // e.g., BMR-2026-001 or GRN-2026-001
    public string PerformedBy { get; set; } = string.Empty;
    public DateTime PerformedAtUtc { get; set; } = DateTime.UtcNow;
    public string? Notes { get; set; }
}

public class PickOrder : AuditableEntity
{
    public string OrderNumber { get; set; } = string.Empty;
    public string ProductionBatchRef { get; set; } = string.Empty; // BMR / Sales Order
    public string Destination { get; set; } = string.Empty; // e.g. Dispensing Booth 2
    public PickOrderStatus Status { get; set; } = PickOrderStatus.Pending;
    public DateTime? RequiredByUtc { get; set; }

    public ICollection<PickOrderLine> Lines { get; set; } = new List<PickOrderLine>();
}

public class PickOrderLine : AuditableEntity
{
    public Guid PickOrderId { get; set; }
    public PickOrder PickOrder { get; set; } = null!;
    public Guid MaterialId { get; set; }
    public Material Material { get; set; } = null!;
    public decimal RequestedQuantity { get; set; }
    public decimal PickedQuantity { get; set; }
    public Guid? AllocatedBatchId { get; set; }
    public BatchLot? AllocatedBatch { get; set; }
}

public class TemperatureLog : BaseEntity
{
    public Guid ZoneId { get; set; }
    public StorageZone Zone { get; set; } = null!;
    public string SensorId { get; set; } = string.Empty;
    public decimal TemperatureCelsius { get; set; }
    public decimal? HumidityPercent { get; set; }
    public bool IsExcursion { get; set; }
    public DateTime RecordedAtUtc { get; set; } = DateTime.UtcNow;
}

public class ExcursionAlert : AuditableEntity
{
    public Guid ZoneId { get; set; }
    public StorageZone Zone { get; set; } = null!;
    public Guid TemperatureLogId { get; set; }
    public ExcursionSeverity Severity { get; set; }
    public decimal RecordedTempCelsius { get; set; }
    public string AllowedRange { get; set; } = string.Empty;
    public string Status { get; set; } = "Open"; // Open, Acknowledged, Resolved
    public string? AiTriageSummary { get; set; }
    public string? ResolutionNotes { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
}

public class SopDocument : AuditableEntity
{
    public string Code { get; set; } = string.Empty; // e.g. SOP-QA-014
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = "QA";
    public string Version { get; set; } = "1.0";
    public string Content { get; set; } = string.Empty;
    public float[]? Embedding { get; set; }
}

/// <summary>
/// Immutable 21 CFR Part 11 Audit Trail. Append-only.
/// </summary>
public class AuditLog : BaseEntity
{
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
    public string UserId { get; set; } = "system";
    public string Username { get; set; } = "system";
    public AuditAction Action { get; set; }
    public string EntityName { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string? OldValuesJson { get; set; }
    public string? NewValuesJson { get; set; }
    public string? Reason { get; set; }
    public string? CorrelationId { get; set; }
}

public class ScanEvent : BaseEntity
{
    public ScanType ScanType { get; set; }
    public ScanAction Action { get; set; }
    public string RawCode { get; set; } = string.Empty;
    public ScanEntityType ResolvedEntityType { get; set; } = ScanEntityType.None;
    public Guid? ResolvedEntityId { get; set; }
    public string? ResolvedLabel { get; set; }
    public string? ReaderDeviceId { get; set; }
    public string ScannedBy { get; set; } = string.Empty;
    public DateTime ScannedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsSuccess { get; set; } = true;
    public string? Notes { get; set; }
}

public class Shipment : AuditableEntity
{
    public string ShipmentNumber { get; set; } = string.Empty;
    public string? SalesOrderRef { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string ShipToAddress { get; set; } = string.Empty;
    public string CarrierName { get; set; } = string.Empty;
    public string? TrackingNumber { get; set; }
    public ShipmentStatus Status { get; set; } = ShipmentStatus.Draft;
    public Guid? PickOrderId { get; set; }
    public DateTime? DispatchedAtUtc { get; set; }
    public DateTime? DeliveredAtUtc { get; set; }
    public string? SapDeliveryNumber { get; set; }
    public string? Notes { get; set; }

    public ICollection<ShipmentLine> Lines { get; set; } = new List<ShipmentLine>();

    public void MarkDispatched(string? trackingNumber, IReadOnlySet<Guid>? recalledBatchIds = null)
    {
        if (Status != ShipmentStatus.Packing && Status != ShipmentStatus.Draft)
            throw new DomainException($"Shipment {ShipmentNumber} cannot be dispatched from {Status}.", "INVALID_SHIPMENT_STATUS");

        foreach (var line in Lines)
        {
            var batch = line.BatchLot ?? throw new DomainException("Shipment line is missing batch lot.", "MISSING_BATCH");
            if (batch.Status != BatchStatus.Approved)
                throw new DomainException($"Cannot dispatch batch {batch.BatchNumber}: status is {batch.Status}.", "DISPATCH_BLOCKED");
            if (batch.StorageBin?.IsLocked == true)
                throw new DomainException($"Cannot dispatch batch {batch.BatchNumber}: storage bin {batch.StorageBin.BinCode} is locked.", "DISPATCH_BLOCKED");
            if (recalledBatchIds != null && recalledBatchIds.Contains(batch.Id))
                throw new DomainException($"Cannot dispatch batch {batch.BatchNumber}: batch is under active recall.", "DISPATCH_BLOCKED");
        }

        Status = ShipmentStatus.Dispatched;
        DispatchedAtUtc = DateTime.UtcNow;
        TrackingNumber = string.IsNullOrWhiteSpace(trackingNumber)
            ? null
            : trackingNumber.Trim();
    }
}

public class ShipmentLine : AuditableEntity
{
    public Guid ShipmentId { get; set; }
    public Shipment Shipment { get; set; } = null!;
    public Guid BatchLotId { get; set; }
    public BatchLot BatchLot { get; set; } = null!;
    public decimal Quantity { get; set; }
    public string UnitOfMeasure { get; set; } = "KG";
}

public class ReturnOrder : AuditableEntity
{
    public string RmaNumber { get; set; } = string.Empty;
    public ReturnType ReturnType { get; set; } = ReturnType.CustomerReturn;
    public string PartyName { get; set; } = string.Empty; // Customer or Supplier
    public string? OriginalOrderRef { get; set; }
    public ReturnCondition Condition { get; set; } = ReturnCondition.Good;
    public ReturnStatus Status { get; set; } = ReturnStatus.Received;
    public ReturnGrade Grade { get; set; } = ReturnGrade.Ungraded;
    public string Reason { get; set; } = string.Empty;
    public string? SapReturnDocNumber { get; set; }
    public DateTime ReceivedAtUtc { get; set; } = DateTime.UtcNow;
    public string? DispositionNotes { get; set; }

    public ICollection<ReturnOrderLine> Lines { get; set; } = new List<ReturnOrderLine>();
}

public class ReturnOrderLine : AuditableEntity
{
    public Guid ReturnOrderId { get; set; }
    public ReturnOrder ReturnOrder { get; set; } = null!;
    public Guid MaterialId { get; set; }
    public Material Material { get; set; } = null!;
    public Guid? BatchLotId { get; set; }
    public BatchLot? BatchLot { get; set; }
    public string? ReturnedBatchNumber { get; set; }
    public decimal Quantity { get; set; }
    public string UnitOfMeasure { get; set; } = "KG";
}

public class SapSyncLog : AuditableEntity
{
    public SapDocumentType DocumentType { get; set; }
    public string LocalEntityName { get; set; } = string.Empty;
    public string LocalEntityId { get; set; } = string.Empty;
    public string LocalReference { get; set; } = string.Empty;
    public string? SapDocumentNumber { get; set; }
    public string SapCompanyCode { get; set; } = "1000";
    public string SapPlantCode { get; set; } = "PL01";
    public SapSyncStatus Status { get; set; } = SapSyncStatus.Pending;
    public string PayloadJson { get; set; } = "{}";
    public string? ResponseJson { get; set; }
    public string? ErrorMessage { get; set; }
    public int RetryCount { get; set; }
    public DateTime? SyncedAtUtc { get; set; }
}

public class ClientTenant : AuditableEntity
{
    public string ClientCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public AllocationPolicy AllocationPolicy { get; set; } = AllocationPolicy.Fefo;
    public int MinShelfLifeDays { get; set; } = 30;
    public decimal StorageRatePerKgDay { get; set; } = 0.50m;
    public decimal PickRatePerUnit { get; set; } = 1.25m;
    public bool IsActive { get; set; } = true;

    public ICollection<ClientActivityCharge> ActivityCharges { get; set; } = new List<ClientActivityCharge>();
}

public class ClientActivityCharge : AuditableEntity
{
    public Guid ClientTenantId { get; set; }
    public ClientTenant ClientTenant { get; set; } = null!;
    public BillableActivityType ActivityType { get; set; }
    public string ReferenceNumber { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal UnitRate { get; set; }
    public decimal TotalAmount { get; set; }
    public DateTime RecordedAtUtc { get; set; } = DateTime.UtcNow;
    public string? Notes { get; set; }
}

public class WavePlan : AuditableEntity
{
    public string WaveNumber { get; set; } = string.Empty;
    public SalesChannelType Channel { get; set; } = SalesChannelType.B2B;
    public string? RouteOrBeatCode { get; set; }
    public int SlaPriority { get; set; } = 1; // 1 = Urgent, 2 = Standard
    public DateTime CutOffUtc { get; set; }
    public WaveStatus Status { get; set; } = WaveStatus.Planned;
    public int OrderCount { get; set; }
    public string? Notes { get; set; }

    public void Release()
    {
        if (Status == WaveStatus.Planned)
            Status = WaveStatus.Released;
    }
}

public class ChannelReservation : AuditableEntity
{
    public SalesChannelType Channel { get; set; }
    public Guid MaterialId { get; set; }
    public Material Material { get; set; } = null!;
    public decimal ReservedQuantity { get; set; }
    public int PriorityOrder { get; set; } = 1;
    public DateTime CutOffUtc { get; set; }
}

public class ReplenishmentTask : AuditableEntity
{
    public string TaskNumber { get; set; } = string.Empty;
    public Guid MaterialId { get; set; }
    public Material Material { get; set; } = null!;
    public string FromZoneOrBin { get; set; } = string.Empty;
    public string ToPickFaceOrLine { get; set; } = string.Empty;
    public decimal RequestedQuantity { get; set; }
    public string TriggerSource { get; set; } = "ForwardPickFace"; // ForwardPickFace or ProductionKanban
    public ReplenishmentStatus Status { get; set; } = ReplenishmentStatus.Pending;
    public DateTime? CompletedAtUtc { get; set; }

    public void MarkCompleted()
    {
        Status = ReplenishmentStatus.Completed;
        CompletedAtUtc = DateTime.UtcNow;
    }
}

public class SerializedUnit : AuditableEntity
{
    public string Sgtin { get; set; } = string.Empty;
    public Guid BatchLotId { get; set; }
    public BatchLot BatchLot { get; set; } = null!;
    public SerializationLevel Level { get; set; } = SerializationLevel.Unit;
    public SerialStatus Status { get; set; } = SerialStatus.Active;
    public Guid? ParentSerialId { get; set; }
    public SerializedUnit? ParentSerial { get; set; }
    public ICollection<SerializedUnit> Children { get; set; } = new List<SerializedUnit>();
}

public class BatchRecall : AuditableEntity
{
    public string RecallNumber { get; set; } = string.Empty;
    public Guid BatchLotId { get; set; }
    public BatchLot BatchLot { get; set; } = null!;
    public RecallClass ClassLevel { get; set; } = RecallClass.ClassI;
    public string Reason { get; set; } = string.Empty;
    public string AffectedCustomersJson { get; set; } = "[]";
    public int CancelledPickOrdersCount { get; set; }
    public decimal UnitsFrozen { get; set; }
    public DateTime InitiatedAtUtc { get; set; } = DateTime.UtcNow;
    public string InitiatedBy { get; set; } = string.Empty;
}

public class ControlledSubstanceLog : BaseEntity
{
    public Guid BatchLotId { get; set; }
    public BatchLot BatchLot { get; set; } = null!;
    public string ActionType { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public string PrimaryOperator { get; set; } = string.Empty;
    public string WitnessUsername { get; set; } = string.Empty;
    public Guid WitnessSignatureId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime RecordedAtUtc { get; set; } = DateTime.UtcNow;
}

public class VaccineKitBundle : AuditableEntity
{
    public string KitNumber { get; set; } = string.Empty;
    public Guid VaccineBatchId { get; set; }
    public BatchLot VaccineBatch { get; set; } = null!;
    public Guid DiluentBatchId { get; set; }
    public BatchLot DiluentBatch { get; set; } = null!;
    public int DosesPerKit { get; set; } = 10;
    public int KitsAssembled { get; set; }
    public DateTime AssembledAtUtc { get; set; } = DateTime.UtcNow;
}

public class DeviationCapa : AuditableEntity
{
    public string CapaNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string SourceType { get; set; } = "ExcursionAlert";
    public string? SourceId { get; set; }
    public Guid? BatchLotId { get; set; }
    public BatchLot? BatchLot { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? RootCause { get; set; }
    public string? CorrectiveAction { get; set; }
    public string? PreventiveAction { get; set; }
    public CapaStatus Status { get; set; } = CapaStatus.Open;
    public string? ClosedBy { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public Guid? ClosureSignatureId { get; set; }

    public void Close(string rootCause, string correctiveAction, string preventiveAction, string closedBy, Guid signatureId)
    {
        RootCause = rootCause;
        CorrectiveAction = correctiveAction;
        PreventiveAction = preventiveAction;
        ClosedBy = closedBy;
        ClosedAtUtc = DateTime.UtcNow;
        ClosureSignatureId = signatureId;
        Status = CapaStatus.Closed;
    }
}
