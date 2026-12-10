using PharmaWms.Domain.Entities;

namespace PharmaWms.Application.Services.Putaway;

public sealed record PutawayRecommendation(
    Guid BinId,
    string BinCode,
    string ZoneCode,
    string ZoneName,
    string ZoneType,
    string StorageCondition,
    decimal AvailableCapacityKg,
    decimal UtilizationPercent,
    int Score,
    string Reason);

public interface ISmartPutawayService
{
    IReadOnlyList<PutawayRecommendation> RecommendBins(BatchLot batch, IReadOnlyList<StorageBin> allBins);
    InventoryMovement ExecutePutaway(BatchLot batch, StorageBin targetBin, string performedBy, string? notes = null);
}
