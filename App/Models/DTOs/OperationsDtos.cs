using PharmaWms.Domain.Enums;

namespace PharmaWms.Application.DTOs;

public sealed record AllocateWithRulesRequest(
    Guid MaterialId,
    decimal Quantity,
    decimal? MaxMrp = null,
    int MinShelfLifeDays = 0,
    AllocationPolicy Policy = AllocationPolicy.Fefo,
    Guid? ClientTenantId = null);

public sealed record CreateWaveRequest(
    SalesChannelType Channel,
    string? RouteOrBeatCode,
    int SlaPriority,
    DateTime CutOffUtc,
    int OrderCount,
    string? Notes = null);

public sealed record CreateReplenishmentRequest(
    Guid MaterialId,
    string FromZoneOrBin,
    string ToPickFaceOrLine,
    decimal RequestedQuantity,
    string TriggerSource = "ForwardPickFace");

public sealed record CreateClientTenantRequest(
    string ClientCode,
    string Name,
    AllocationPolicy AllocationPolicy,
    int MinShelfLifeDays,
    decimal StorageRatePerKgDay,
    decimal PickRatePerUnit);

public sealed record RecordClientChargeRequest(
    Guid ClientTenantId,
    BillableActivityType ActivityType,
    string ReferenceNumber,
    decimal Quantity);

public sealed record CreateChannelReservationRequest(
    SalesChannelType Channel,
    Guid MaterialId,
    decimal ReservedQuantity,
    int PriorityOrder,
    DateTime CutOffUtc);

public sealed record GradeReturnRequest(ReturnGrade Grade, string? Notes = null);
