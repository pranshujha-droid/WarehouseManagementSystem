using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Domain.Attributes;
using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Application.Services;

[Service]
public sealed class StorageConditionMatchRule : IPutawayScoringRule
{
    public (int ScoreDelta, string? Reason) Evaluate(BatchLot batch, StorageBin bin, ZoneType preferredZoneType)
        => bin.Zone.StorageCondition == batch.Material.RequiredStorage
            ? (30, $"Matches {batch.Material.RequiredStorage} temp")
            : (0, null);
}
