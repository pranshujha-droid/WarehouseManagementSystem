using PharmaWms.Application.Common.Exceptions;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Domain.Attributes;
using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Application.Services.Putaway;

[Service]
public sealed class SmartPutawayService(
    IEnumerable<IPutawayScoringRule> scoringRules) : ISmartPutawayService
{
    public IReadOnlyList<PutawayRecommendation> RecommendBins(
        BatchLot batch,
        IReadOnlyList<StorageBin> allBins)
    {
        var requiredQty = batch.AvailableQuantity > 0 ? batch.AvailableQuantity : batch.InitialQuantity;
        var material = batch.Material;

        var preferredZoneType = batch.Status switch
        {
            BatchStatus.Quarantine or BatchStatus.QcTesting => ZoneType.ReceivingQuarantine,
            BatchStatus.Rejected => ZoneType.RejectedHold,
            _ when material.IsControlledSubstance => ZoneType.ControlledNarcotics,
            _ when material.RequiredStorage is StorageCondition.ColdChain
                or StorageCondition.Freezer
                or StorageCondition.UltraLow => ZoneType.ColdStorage,
            _ => ZoneType.ApprovedStorage
        };

        var recommendations = new List<PutawayRecommendation>();

        foreach (var bin in allBins)
        {
            if (bin.Zone == null || !bin.Zone.IsActive || !bin.HasCapacityFor(requiredQty))
                continue;

            if (batch.Status == BatchStatus.Approved &&
                bin.Zone.StorageCondition != material.RequiredStorage &&
                preferredZoneType == ZoneType.ColdStorage)
            {
                continue;
            }

            int score = 0;
            var reasons = new List<string>();
            foreach (var rule in scoringRules)
            {
                var (delta, reason) = rule.Evaluate(batch, bin, preferredZoneType);
                score += delta;
                if (!string.IsNullOrWhiteSpace(reason))
                    reasons.Add(reason);
            }

            if (score == 0)
                continue;

            var util = bin.MaxCapacityKg > 0 ? (bin.CurrentLoadKg / bin.MaxCapacityKg) * 100m : 0m;
            recommendations.Add(new PutawayRecommendation(
                bin.Id,
                bin.BinCode,
                bin.Zone.Code,
                bin.Zone.Name,
                bin.Zone.ZoneType.ToString(),
                bin.Zone.StorageCondition.ToString(),
                bin.RemainingCapacityKg,
                Math.Round(util, 1),
                score,
                string.Join("; ", reasons)));
        }

        return recommendations
            .OrderByDescending(r => r.Score)
            .ThenBy(r => r.UtilizationPercent)
            .Take(5)
            .ToList();
    }

    public InventoryMovement ExecutePutaway(
        BatchLot batch,
        StorageBin targetBin,
        string performedBy,
        string? notes = null)
    {
        if (targetBin.IsLocked)
            throw new DomainException($"Target bin {targetBin.BinCode} is locked.", "BIN_LOCKED");

        var qty = batch.AvailableQuantity > 0 ? batch.AvailableQuantity : batch.InitialQuantity;
        if (!targetBin.HasCapacityFor(qty) && batch.StorageBinId != targetBin.Id)
            throw new DomainException(
                $"Bin {targetBin.BinCode} only has {targetBin.RemainingCapacityKg:0.##} kg capacity remaining (required: {qty:0.##} kg).",
                "BIN_CAPACITY_EXCEEDED");

        if (batch.Status == BatchStatus.Approved &&
            targetBin.Zone != null &&
            targetBin.Zone.StorageCondition != batch.Material.RequiredStorage)
        {
            throw new DomainException(
                $"Storage condition mismatch: {batch.Material.Sku} requires {batch.Material.RequiredStorage}, but {targetBin.BinCode} is {targetBin.Zone.StorageCondition}.",
                "STORAGE_CONDITION_MISMATCH");
        }

        var fromBinId = batch.StorageBinId;
        if (batch.StorageBin != null && fromBinId != targetBin.Id)
        {
            batch.StorageBin.ReleaseLoad(qty);
        }

        if (fromBinId != targetBin.Id)
        {
            targetBin.AllocateLoad(qty);
        }

        batch.StorageBinId = targetBin.Id;
        batch.StorageBin = targetBin;

        return new InventoryMovement
        {
            BatchLotId = batch.Id,
            MovementType = MovementType.Putaway,
            FromBinId = fromBinId,
            ToBinId = targetBin.Id,
            Quantity = qty,
            UnitOfMeasure = batch.UnitOfMeasure,
            ReferenceNumber = batch.BatchNumber,
            PerformedBy = performedBy,
            PerformedAtUtc = DateTime.UtcNow,
            Notes = notes ?? $"Smart put-away to {targetBin.BinCode}"
        };
    }
}
