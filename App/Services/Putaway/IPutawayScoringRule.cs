using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Application.Common.Interfaces;

public interface IPutawayScoringRule
{
    (int ScoreDelta, string? Reason) Evaluate(BatchLot batch, StorageBin bin, ZoneType preferredZoneType);
}
