using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Domain.Attributes;
using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Application.Services;

[Service]
public sealed class SkuConsolidationRule : IPutawayScoringRule
{
    public (int ScoreDelta, string? Reason) Evaluate(BatchLot batch, StorageBin bin, ZoneType preferredZoneType)
        => bin.Batches.Any(b => b.MaterialId == batch.MaterialId && b.Id != batch.Id)
            ? (10, "Consolidates same SKU")
            : (0, null);
}
