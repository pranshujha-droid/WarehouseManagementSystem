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
    LoginFailed = 6
}
