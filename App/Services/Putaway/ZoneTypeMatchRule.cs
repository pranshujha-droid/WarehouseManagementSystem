using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Domain.Attributes;
using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Application.Services;

[Service]
public sealed class ZoneTypeMatchRule : IPutawayScoringRule
{
    public (int ScoreDelta, string? Reason) Evaluate(BatchLot batch, StorageBin bin, ZoneType preferredZoneType)
        => bin.Zone.ZoneType == preferredZoneType ? (50, $"Matches {preferredZoneType}") : (0, null);
}
