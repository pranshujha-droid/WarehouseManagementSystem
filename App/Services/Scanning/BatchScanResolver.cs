using Microsoft.EntityFrameworkCore;
using PharmaWms.Application.Common.Exceptions;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Application.DTOs;
using PharmaWms.Application.Services.Putaway;
using PharmaWms.Domain.Attributes;
using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Application.Services;

[Service]
public sealed class BatchScanResolver : IScanTargetResolver
{
    private readonly IAppDbContext _db;
    private readonly ISmartPutawayService _putaway;

    public BatchScanResolver(IAppDbContext db, ISmartPutawayService putaway)
    {
        _db = db;
        _putaway = putaway;
    }

    public int Priority => 1;

    public async Task<ScanResolutionResult?> TryResolveAsync(
        ParsedScanCode parsed,
        ScanRequest request,
        string username,
        CancellationToken ct)
    {
        var batch = await _db.BatchLots
            .Include(b => b.Material)
            .Include(b => b.StorageBin).ThenInclude(bin => bin!.Zone)
            .FirstOrDefaultAsync(b =>
                b.BatchNumber == parsed.NormalizedLookup ||
                b.Barcode == parsed.RawCode ||
                b.RfidEpc == parsed.RawCode, ct);

        if (batch is null) return null;

        string? actionResult = null;
        if (request.Action == ScanAction.Putaway && request.TargetBinId.HasValue)
        {
            var targetBin = await _db.StorageBins
                .Include(b => b.Zone)
                .FirstOrDefaultAsync(b => b.Id == request.TargetBinId.Value, ct);
            if (targetBin != null)
            {
                var movement = _putaway.ExecutePutaway(batch, targetBin, username, $"Scan put-away ({request.ScanType})");
                _db.InventoryMovements.Add(movement);
                actionResult = $"Put away to {targetBin.BinCode}";
            }
        }
        else if (request.Action == ScanAction.CycleCount && request.Quantity.HasValue)
        {
            if (request.Quantity.Value < 0)
                throw new DomainException("Cycle count quantity cannot be negative.", "INVALID_QUANTITY");
            if (batch.Status is BatchStatus.Quarantine or BatchStatus.Rejected)
                throw new DomainException($"Cannot cycle-count {batch.Status} batch {batch.BatchNumber}.", "INVALID_BATCH_STATUS");

            var delta = request.Quantity.Value - batch.AvailableQuantity;
            batch.AvailableQuantity = request.Quantity.Value;
            _db.InventoryMovements.Add(new InventoryMovement
            {
                BatchLotId = batch.Id,
                MovementType = MovementType.CycleCountAdjustment,
                FromBinId = batch.StorageBinId,
                ToBinId = batch.StorageBinId,
                Quantity = Math.Abs(delta),
                UnitOfMeasure = batch.UnitOfMeasure,
                ReferenceNumber = $"CC-{DateTime.UtcNow:yyyyMMddHHmm}",
                PerformedBy = username,
                Notes = $"Scan cycle count delta {delta:+0.##;-0.##;0}"
            });
            actionResult = $"Cycle count updated to {request.Quantity.Value} {batch.UnitOfMeasure}";
        }

        return new ScanResolutionResult(
            true,
            ScanEntityType.BatchLot,
            batch.Id,
            $"{batch.BatchNumber} ({batch.Material.Sku})",
            new
            {
                batch.Id,
                batch.BatchNumber,
                MaterialSku = batch.Material.Sku,
                MaterialName = batch.Material.Name,
                Status = batch.Status.ToString(),
                batch.AvailableQuantity,
                batch.ReservedQuantity,
                batch.UnitOfMeasure,
                batch.ExpiryDateUtc,
                BinCode = batch.StorageBin?.BinCode,
                ZoneCode = batch.StorageBin?.Zone?.Code,
                batch.Barcode,
                batch.RfidEpc
            },
            actionResult);
    }
}
