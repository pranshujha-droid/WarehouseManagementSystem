using PharmaWms.Domain.Enums;

namespace PharmaWms.Application.DTOs;

public sealed record AggregateSerialsRequest(
    Guid BatchLotId,
    string ParentSgtin,
    SerializationLevel ParentLevel,
    IReadOnlyList<string> ChildSgtins,
    SerializationLevel ChildLevel);

public sealed record VerifyDecommissionSerialRequest(SerialStatus TargetStatus = SerialStatus.Decommissioned);

public sealed record RecordTorRequest(decimal ExposureMinutes, VvmStage? UpdatedVvmStage = null);

public sealed record ExecuteRecallRequest(
    Guid BatchLotId,
    RecallClass ClassLevel,
    string Reason,
    ESignatureVerificationDto? ESignature = null);

public sealed record DualCustodyMovementRequest(
    Guid BatchLotId,
    string ActionType,
    decimal Quantity,
    string WitnessUsername,
    string WitnessPassword,
    string Reason,
    string? PrimaryPassword = null);

public sealed record AssembleVaccineKitRequest(
    Guid VaccineBatchId,
    Guid DiluentBatchId,
    int DosesPerKit,
    int KitsCount);

public sealed record CreateCapaRequest(
    string Title,
    string SourceType,
    string? SourceId,
    Guid? BatchLotId,
    string Description);

public sealed record CloseCapaRequest(
    string RootCause,
    string CorrectiveAction,
    string PreventiveAction,
    string QaPassword);
