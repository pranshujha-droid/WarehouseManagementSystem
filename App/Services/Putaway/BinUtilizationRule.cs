using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Domain.Attributes;
using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Application.Services;

[Service]
public sealed class BinUtilizationRule : IPutawayScoringRule
{
    public (int ScoreDelta, string? Reason) Evaluate(BatchLot batch, StorageBin bin, ZoneType preferredZoneType)
    {
        var util = bin.MaxCapacityKg > 0 ? (bin.CurrentLoadKg / bin.MaxCapacityKg) * 100m : 0m;
        return util < 60m ? (10, "Low bin utilization") : (0, null);
    }
}
