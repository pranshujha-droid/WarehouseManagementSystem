namespace PharmaWms.Domain.Enums;

public enum MaterialType
{
    ActivePharmaceuticalIngredient = 1, // API
    Excipient = 2,
    PrimaryPackaging = 3,
    SecondaryPackaging = 4,
    FinishedProduct = 5,
    ReferenceStandard = 6
}

public enum StorageCondition
{
    Ambient = 1,          // 15-25°C
    ControlledRoom = 2,   // 20-25°C
    ColdChain = 3,        // 2-8°C
    Freezer = 4,          // -20°C
    UltraLow = 5          // -80°C
}

public enum ZoneType
{
    ReceivingQuarantine = 1,
    ApprovedStorage = 2,
    ColdStorage = 3,
    ControlledNarcotics = 4,
    Hazmat = 5,
    RejectedHold = 6,
    DispensingStaging = 7
}

public enum BatchStatus
{
    Quarantine = 1,
    QcTesting = 2,
    Approved = 3,
    OnHold = 4,
    Rejected = 5,
    Exhausted = 6,
    Expired = 7
}

public enum GrnStatus
{
    Draft = 1,
    ReceivedInQuarantine = 2,
    PartiallyDispositioned = 3,
    Completed = 4,
    Cancelled = 5
}

public enum DispositionAction
{
    ReleaseToApproved = 1,
    PlaceOnHold = 2,
    Reject = 3
}

public enum PickOrderStatus
{
    Pending = 1,
    Allocated = 2,
    InProgress = 3,
    Completed = 4,
    Cancelled = 5
}

public enum MovementType
{
    Receipt = 1,
    Putaway = 2,
    BinTransfer = 3,
    ProductionIssue = 4,
    Dispatch = 5,
    CycleCountAdjustment = 6,
    QuarantineHold = 7,
    ScrapRejection = 8
}

public enum ExcursionSeverity
{
    Warning = 1,
    Critical = 2
}

public enum UserRole
{
    WarehouseOperator = 1,
    QcAnalyst = 2,
    QaOfficer = 3,
    WarehouseManager = 4,
    Admin = 5
}

public enum AuditAction
{
    Create = 1,
    Update = 2,
    Delete = 3,
    ESignature = 4,
    Login = 5,
    LoginFailed = 6,
    Logout = 7,
    PasswordChanged = 8
}

public enum ScanType
{
    Barcode = 1,
    QrCode = 2,
    RfidEpc = 3,
    Gs1128 = 4
}

public enum ScanAction
{
    Lookup = 1,
    Putaway = 2,
    Pick = 3,
    Ship = 4,
    CycleCount = 5,
    ReturnReceipt = 6
}

public enum ShipmentStatus
{
    Draft = 1,
    Packing = 2,
    Dispatched = 3,
    Delivered = 4,
    Cancelled = 5
}

public enum ReturnType
{
    CustomerReturn = 1,
    SupplierReturn = 2
}

public enum ReturnCondition
{
    Good = 1,
    Damaged = 2,
    Expired = 3,
    Recall = 4,
    TemperatureExcursion = 5
}

public enum ReturnStatus
{
    Received = 1,
    QuarantineInspection = 2,
    Restocked = 3,
    Scrapped = 4,
    ReturnedToVendor = 5
}

public enum SapDocumentType
{
    GoodsReceipt = 1,      // MIGO 101
    TransferPosting = 2,   // MIGO 311
    GoodsIssue = 3,        // MIGO 261 / VL02N
    OutboundDelivery = 4,  // VL01N / VL02N
    ReturnDelivery = 5,    // VL01N RE
    VendorInvoice = 6      // MIRO
}

public enum SapSyncStatus
{
    Pending = 1,
    Synced = 2,
    Failed = 3,
    Retrying = 4
}

public enum ScanEntityType
{
    None = 0,
    BatchLot = 1,
    StorageBin = 2,
    Material = 3
}

public enum AllocationPolicy
{
    Fefo = 1,
    Fifo = 2,
    Lifo = 3
}

public enum SalesChannelType
{
    B2B = 1,
    D2C = 2,
    Marketplace = 3,
    FactoryProduction = 4,
    DistributorRoute = 5
}

public enum BillableActivityType
{
    InboundReceiving = 1,
    StorageDaily = 2,
    PickAndPack = 3,
    Dispatch = 4,
    ReturnProcessing = 5
}

public enum ReturnGrade
{
    Ungraded = 0,
    GradeA_Restock = 1,
    GradeB_Repack = 2,
    GradeC_Scrap = 3
}

public enum WaveStatus
{
    Planned = 1,
    Released = 2,
    InProgress = 3,
    Completed = 4
}

public enum ReplenishmentStatus
{
    Pending = 1,
    Completed = 2,
    Cancelled = 3
}

public enum SerializationLevel
{
    Unit = 1,
    InnerCarton = 2,
    MasterCase = 3,
    PalletSscc = 4
}

public enum SerialStatus
{
    Active = 1,
    Allocated = 2,
    Shipped = 3,
    Returned = 4,
    Decommissioned = 5
}

public enum VvmStage
{
    Stage1_Good = 1,
    Stage2_Usable = 2,
    Stage3_DiscardPoint = 3,
    Stage4_Expired = 4
}

public enum RecallClass
{
    ClassI = 1,
    ClassII = 2,
    ClassIII = 3
}

public enum CapaStatus
{
    Open = 1,
    Investigating = 2,
    ActionPlan = 3,
    Closed = 4
}
