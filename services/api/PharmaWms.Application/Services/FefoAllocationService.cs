using PharmaWms.Application.Common.Exceptions;
using PharmaWms.Application.DTOs;
using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Application.Services;

/// <summary>
/// Pure FEFO (First-Expired, First-Out) allocation engine for GxP-compliant picking.
/// Only Approved, non-expired batches with available quantity > 0 are eligible.
/// </summary>
public sealed class FefoAllocationService
{
    public IReadOnlyList<FefoAllocationSuggestion> Allocate(
        IEnumerable<BatchLot> candidateBatches,
        decimal requestedQuantity,
        DateTime utcNow)
    {
        if (requestedQuantity <= 0)
            throw new DomainException("Requested quantity must be greater than zero.", "INVALID_QUANTITY");

        var eligible = candidateBatches
            .Where(b => b.Status == BatchStatus.Approved
                        && b.AvailableQuantity > 0
                        && b.ExpiryDateUtc > utcNow)
            .OrderBy(b => b.ExpiryDateUtc)
            .ThenBy(b => b.CreatedAtUtc)
            .ToList();

        var totalAvailable = eligible.Sum(b => b.AvailableQuantity);
        if (totalAvailable < requestedQuantity)
        {
            throw new DomainException(
                $"Insufficient approved, non-expired stock. Requested: {requestedQuantity}, Available: {totalAvailable}.",
                "INSUFFICIENT_FEFO_STOCK");
        }

        var allocations = new List<FefoAllocationSuggestion>();
        var remaining = requestedQuantity;

        foreach (var batch in eligible)
        {
            if (remaining <= 0) break;

            var take = Math.Min(batch.AvailableQuantity, remaining);
            allocations.Add(new FefoAllocationSuggestion(
                batch.Id,
                batch.BatchNumber,
                batch.StorageBin?.BinCode,
                batch.ExpiryDateUtc,
                take));

            remaining -= take;
        }

        return allocations;
    }
}
