using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PharmaWms.Application.Common.Exceptions;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Application.DTOs;
using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Api.Controllers;

[ApiController]
[Route("api/shipping-returns")]
[Authorize]
public sealed class ShippingReturnsController : ControllerBase
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IInventoryRealtimeNotifier _notifier;
    private readonly ISapSyncService _sapSync;
    private readonly IPasswordHasher _hasher;

    public ShippingReturnsController(
        IAppDbContext db,
        ICurrentUserService currentUser,
        IInventoryRealtimeNotifier notifier,
        ISapSyncService sapSync,
        IPasswordHasher hasher)
    {
        _db = db;
        _currentUser = currentUser;
        _notifier = notifier;
        _sapSync = sapSync;
        _hasher = hasher;
    }

    [HttpGet("shipments")]
    public async Task<ActionResult<object>> GetShipments(CancellationToken ct)
    {
        var shipments = await _db.Shipments
            .Include(s => s.Lines).ThenInclude(l => l.BatchLot).ThenInclude(b => b.Material)
            .AsNoTracking()
            .OrderByDescending(s => s.CreatedAtUtc)
            .Take(50)
            .Select(s => new
            {
                s.Id,
                s.ShipmentNumber,
                s.SalesOrderRef,
                s.CustomerName,
                s.ShipToAddress,
                s.CarrierName,
                s.TrackingNumber,
                Status = s.Status.ToString(),
                s.DispatchedAtUtc,
                s.SapDeliveryNumber,
                s.CreatedAtUtc,
                Lines = s.Lines.Select(l => new
                {
                    l.Id,
                    BatchNumber = l.BatchLot.BatchNumber,
                    MaterialSku = l.BatchLot.Material.Sku,
                    MaterialName = l.BatchLot.Material.Name,
                    l.Quantity,
                    l.UnitOfMeasure
                })
            })
            .ToListAsync(ct);

        return Ok(shipments);
    }

    [HttpPost("shipments")]
    [Authorize(Roles = "WarehouseOperator,WarehouseManager,Admin")]
    public async Task<ActionResult<object>> CreateShipment([FromBody] CreateShipmentRequest req, CancellationToken ct)
    {
        if (req.Lines.Count == 0)
            throw new DomainException("Shipment must include at least one line.", "EMPTY_SHIPMENT");

        var shipmentNumber = $"SHP-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}";
        var shipment = new Shipment
        {
            ShipmentNumber = shipmentNumber,
            SalesOrderRef = req.SalesOrderRef,
            CustomerName = req.CustomerName.Trim(),
            ShipToAddress = req.ShipToAddress.Trim(),
            CarrierName = req.CarrierName.Trim(),
            PickOrderId = req.PickOrderId,
            Status = ShipmentStatus.Packing,
            Notes = req.Notes
        };

        foreach (var lineReq in req.Lines)
        {
            var batch = await _db.BatchLots
                .Include(b => b.Material)
                .FirstOrDefaultAsync(b => b.Id == lineReq.BatchLotId, ct)
                ?? throw new NotFoundDomainException(nameof(BatchLot), lineReq.BatchLotId);

            batch.Allocate(lineReq.Quantity);

            shipment.Lines.Add(new ShipmentLine
            {
                BatchLotId = batch.Id,
                Quantity = lineReq.Quantity,
                UnitOfMeasure = batch.UnitOfMeasure
            });
        }

        _db.Shipments.Add(shipment);
        await _db.SaveChangesAsync(ct);

        await _notifier.BroadcastInventoryChangedAsync(
            "ShipmentCreated",
            nameof(Shipment),
            shipment.Id.ToString(),
            $"Shipment {shipment.ShipmentNumber} packed for {shipment.CustomerName}",
            ct: ct);

        return CreatedAtAction(nameof(GetShipments), new { shipment.Id, shipment.ShipmentNumber, Status = shipment.Status.ToString() });
    }

    [HttpPost("shipments/{id:guid}/dispatch")]
    [Authorize(Roles = "WarehouseOperator,WarehouseManager,Admin")]
    public async Task<ActionResult<object>> DispatchShipment(Guid id, [FromBody] DispatchShipmentRequest req, CancellationToken ct)
    {
        var shipment = await _db.Shipments
            .Include(s => s.Lines).ThenInclude(l => l.BatchLot).ThenInclude(b => b.StorageBin)
            .FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new NotFoundDomainException(nameof(Shipment), id);

        if (shipment.Status == ShipmentStatus.Dispatched)
            throw new DomainException("Shipment is already dispatched.", "ALREADY_DISPATCHED");

        var batchIds = shipment.Lines.Select(l => l.BatchLotId).Distinct().ToList();
        var recalledIds = (await _db.BatchRecalls
            .AsNoTracking()
            .Where(r => batchIds.Contains(r.BatchLotId))
            .Select(r => r.BatchLotId)
            .ToListAsync(ct)).ToHashSet();

        try
        {
            shipment.MarkDispatched(req.TrackingNumber, recalledIds);
        }
        catch (DomainException ex) when (ex.Code == "DISPATCH_BLOCKED")
        {
            _db.AuditLogs.Add(new AuditLog
            {
                Username = _currentUser.Username,
                Action = AuditAction.Update,
                EntityName = nameof(Shipment),
                EntityId = shipment.Id.ToString(),
                Reason = $"Blocked dispatch of {shipment.ShipmentNumber}: {ex.Message}"
            });
            await _db.SaveChangesAsync(ct);
            return Conflict(new { error = ex.Code, message = ex.Message });
        }

        foreach (var line in shipment.Lines)
        {
            var batch = line.BatchLot;
            batch.ConsumeReserved(line.Quantity);
            batch.StorageBin?.ReleaseLoad(line.Quantity);

            _db.InventoryMovements.Add(new InventoryMovement
            {
                BatchLotId = batch.Id,
                MovementType = MovementType.Dispatch,
                FromBinId = batch.StorageBinId,
                Quantity = line.Quantity,
                UnitOfMeasure = line.UnitOfMeasure,
                ReferenceNumber = shipment.ShipmentNumber,
                PerformedBy = _currentUser.Username,
                Notes = $"Dispatched to {shipment.CustomerName} via {shipment.CarrierName} ({shipment.TrackingNumber})"
            });
        }

        await _db.SaveChangesAsync(ct);

        if (req.SyncToSap)
        {
            var sapLog = await _sapSync.SyncAsync(
                SapDocumentType.OutboundDelivery,
                nameof(Shipment),
                shipment.Id.ToString(),
                shipment.ShipmentNumber,
                new
                {
                    shipment.ShipmentNumber,
                    shipment.SalesOrderRef,
                    shipment.CustomerName,
                    shipment.CarrierName,
                    shipment.TrackingNumber,
                    Lines = shipment.Lines.Select(l => new { l.BatchLotId, l.Quantity, l.UnitOfMeasure })
                },
                ct);

            if (sapLog.Status == SapSyncStatus.Synced)
            {
                shipment.SapDeliveryNumber = sapLog.SapDocumentNumber;
                await _db.SaveChangesAsync(ct);
            }
        }

        await _notifier.BroadcastInventoryChangedAsync(
            "ShipmentDispatched",
            nameof(Shipment),
            shipment.Id.ToString(),
            $"Dispatched {shipment.ShipmentNumber} ({shipment.TrackingNumber})",
            new { shipment.ShipmentNumber, shipment.TrackingNumber, shipment.SapDeliveryNumber },
            ct);

        return Ok(new
        {
            shipment.Id,
            shipment.ShipmentNumber,
            Status = shipment.Status.ToString(),
            shipment.TrackingNumber,
            shipment.SapDeliveryNumber
        });
    }

    [HttpGet("returns")]
    public async Task<ActionResult<object>> GetReturns(CancellationToken ct)
    {
        var returns = await _db.ReturnOrders
            .Include(r => r.Lines).ThenInclude(l => l.Material)
            .AsNoTracking()
            .OrderByDescending(r => r.CreatedAtUtc)
            .Take(50)
            .Select(r => new
            {
                r.Id,
                r.RmaNumber,
                ReturnType = r.ReturnType.ToString(),
                r.PartyName,
                r.OriginalOrderRef,
                Condition = r.Condition.ToString(),
                Status = r.Status.ToString(),
                r.Reason,
                r.SapReturnDocNumber,
                r.ReceivedAtUtc,
                r.DispositionNotes,
                Lines = r.Lines.Select(l => new
                {
                    l.Id,
                    MaterialSku = l.Material.Sku,
                    MaterialName = l.Material.Name,
                    l.ReturnedBatchNumber,
                    l.Quantity,
                    l.UnitOfMeasure
                })
            })
            .ToListAsync(ct);

        return Ok(returns);
    }

    [HttpPost("returns")]
    [Authorize(Roles = "WarehouseOperator,WarehouseManager,QaOfficer,Admin")]
    public async Task<ActionResult<object>> CreateReturn([FromBody] CreateReturnOrderRequest req, CancellationToken ct)
    {
        if (req.Lines.Count == 0)
            throw new DomainException("Return order must contain at least one line.", "EMPTY_RETURN");

        var rmaNumber = $"RMA-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}";
        var quarantineBin = await _db.StorageBins
            .Include(b => b.Zone)
            .FirstOrDefaultAsync(b => b.Zone.ZoneType == ZoneType.ReceivingQuarantine && !b.IsLocked, ct);

        var rma = new ReturnOrder
        {
            RmaNumber = rmaNumber,
            ReturnType = req.ReturnType,
            PartyName = req.PartyName.Trim(),
            OriginalOrderRef = req.OriginalOrderRef,
            Condition = req.Condition,
            Status = ReturnStatus.QuarantineInspection,
            Reason = req.Reason.Trim()
        };

        foreach (var lineReq in req.Lines)
        {
            if (lineReq.Quantity <= 0)
                throw new DomainException("Return quantity must be positive.", "INVALID_QUANTITY");

            var material = await _db.Materials.FindAsync([lineReq.MaterialId], ct)
                ?? throw new NotFoundDomainException(nameof(Material), lineReq.MaterialId);

            var originalBatch = lineReq.BatchLotId.HasValue
                ? await _db.BatchLots.AsNoTracking().FirstOrDefaultAsync(b => b.Id == lineReq.BatchLotId.Value, ct)
                : null;

            // GxP: Customer returns must enter Quarantine batch until QA inspection
            var retBatchNumber = string.IsNullOrWhiteSpace(lineReq.ReturnedBatchNumber)
                ? $"RET-{DateTime.UtcNow:yyMMdd}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}"
                : $"{lineReq.ReturnedBatchNumber.Trim()}-RMA";

            var quarantineBatch = new BatchLot
            {
                BatchNumber = retBatchNumber,
                MaterialId = material.Id,
                StorageBinId = quarantineBin?.Id,
                InitialQuantity = lineReq.Quantity,
                AvailableQuantity = lineReq.Quantity,
                UnitOfMeasure = material.UnitOfMeasure,
                Status = BatchStatus.Quarantine,
                ManufacturedDateUtc = originalBatch?.ManufacturedDateUtc ?? DateTime.UtcNow.AddMonths(-3),
                ExpiryDateUtc = originalBatch?.ExpiryDateUtc ?? DateTime.UtcNow.AddDays(material.ShelfLifeDays),
                QaDispositionNotes = $"Returned via {rmaNumber} ({req.Condition}): {req.Reason}"
            };

            if (quarantineBin != null)
            {
                quarantineBin.CurrentLoadKg += lineReq.Quantity;
            }

            _db.BatchLots.Add(quarantineBatch);
            _db.InventoryMovements.Add(new InventoryMovement
            {
                BatchLot = quarantineBatch,
                MovementType = MovementType.QuarantineHold,
                ToBinId = quarantineBin?.Id,
                Quantity = lineReq.Quantity,
                UnitOfMeasure = material.UnitOfMeasure,
                ReferenceNumber = rmaNumber,
                PerformedBy = _currentUser.Username,
                Notes = $"Return received in quarantine ({req.ReturnType})"
            });

            rma.Lines.Add(new ReturnOrderLine
            {
                MaterialId = material.Id,
                BatchLot = quarantineBatch,
                ReturnedBatchNumber = retBatchNumber,
                Quantity = lineReq.Quantity,
                UnitOfMeasure = material.UnitOfMeasure
            });
        }

        _db.ReturnOrders.Add(rma);
        await _db.SaveChangesAsync(ct);

        await _notifier.BroadcastInventoryChangedAsync(
            "ReturnReceived",
            nameof(ReturnOrder),
            rma.Id.ToString(),
            $"Return {rma.RmaNumber} received into Quarantine from {rma.PartyName}",
            ct: ct);

        return CreatedAtAction(nameof(GetReturns), new { rma.Id, rma.RmaNumber, Status = rma.Status.ToString() });
    }

    [HttpPost("returns/{id:guid}/disposition")]
    [Authorize(Roles = "QaOfficer,WarehouseManager,Admin")]
    public async Task<ActionResult<object>> DispositionReturn(Guid id, [FromBody] DispositionReturnRequest req, CancellationToken ct)
    {
        var rma = await _db.ReturnOrders
            .Include(r => r.Lines).ThenInclude(l => l.BatchLot).ThenInclude(b => b!.StorageBin)
            .FirstOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new NotFoundDomainException(nameof(ReturnOrder), id);

        if (req.TargetStatus == ReturnStatus.Restocked)
        {
            if (rma.Condition is ReturnCondition.Recall or ReturnCondition.TemperatureExcursion)
                throw new DomainException($"Cannot restock a return with condition {rma.Condition}.", "RESTOCK_BLOCKED");

            if (req.ESignature is null || string.IsNullOrWhiteSpace(req.ESignature.Password) || string.IsNullOrWhiteSpace(req.ESignature.Reason))
                throw new DomainException("Restocking a return requires 21 CFR Part 11 e-signature verification.", "ESIGN_REQUIRED");

            if (!Guid.TryParse(_currentUser.UserId, out var userId))
                throw new UnauthorizedDomainException();

            var signer = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
                ?? throw new UnauthorizedDomainException();

            if (!_hasher.Verify(req.ESignature.Password, signer.PasswordHash))
                throw new UnauthorizedDomainException("Electronic signature password verification failed.");

            _db.ESignatures.Add(ESignatureRecord.Create(
                signer, "RETURN_RESTOCK", nameof(ReturnOrder), rma.Id, req.ESignature.Meaning, req.ESignature.Reason, _currentUser.IpAddress));
        }

        rma.Status = req.TargetStatus;
        rma.DispositionNotes = req.Notes;

        foreach (var line in rma.Lines)
        {
            if (line.BatchLot == null) continue;
            var batch = line.BatchLot;

            if (req.TargetStatus == ReturnStatus.Restocked)
            {
                var fromBinId = batch.StorageBinId;
                batch.Status = BatchStatus.Approved;
                if (req.RestockBinId.HasValue)
                {
                    var destBin = await _db.StorageBins.FindAsync([req.RestockBinId.Value], ct);
                    if (destBin != null)
                    {
                        batch.StorageBin?.ReleaseLoad(line.Quantity);
                        destBin.AllocateLoad(line.Quantity);
                        batch.StorageBinId = destBin.Id;
                    }
                }

                _db.InventoryMovements.Add(new InventoryMovement
                {
                    BatchLotId = batch.Id,
                    MovementType = MovementType.Putaway,
                    FromBinId = fromBinId,
                    ToBinId = batch.StorageBinId,
                    Quantity = line.Quantity,
                    UnitOfMeasure = line.UnitOfMeasure,
                    ReferenceNumber = rma.RmaNumber,
                    PerformedBy = _currentUser.Username,
                    Notes = "QA-approved return restocked"
                });
            }
            else if (req.TargetStatus == ReturnStatus.Scrapped || req.TargetStatus == ReturnStatus.ReturnedToVendor)
            {
                batch.Status = BatchStatus.Rejected;
                batch.AvailableQuantity = 0m;
                if (batch.StorageBin != null)
                    batch.StorageBin.CurrentLoadKg = Math.Max(0m, batch.StorageBin.CurrentLoadKg - line.Quantity);

                _db.InventoryMovements.Add(new InventoryMovement
                {
                    BatchLotId = batch.Id,
                    MovementType = MovementType.ScrapRejection,
                    FromBinId = batch.StorageBinId,
                    Quantity = line.Quantity,
                    UnitOfMeasure = line.UnitOfMeasure,
                    ReferenceNumber = rma.RmaNumber,
                    PerformedBy = _currentUser.Username,
                    Notes = $"Return disposition: {req.TargetStatus}"
                });
            }
        }

        await _db.SaveChangesAsync(ct);

        if (req.SyncToSap)
        {
            var sapLog = await _sapSync.SyncAsync(
                SapDocumentType.ReturnDelivery,
                nameof(ReturnOrder),
                rma.Id.ToString(),
                rma.RmaNumber,
                new
                {
                    rma.RmaNumber,
                    ReturnType = rma.ReturnType.ToString(),
                    rma.PartyName,
                    Disposition = req.TargetStatus.ToString(),
                    Lines = rma.Lines.Select(l => new { l.ReturnedBatchNumber, l.Quantity })
                },
                ct);

            if (sapLog.Status == SapSyncStatus.Synced)
            {
                rma.SapReturnDocNumber = sapLog.SapDocumentNumber;
                await _db.SaveChangesAsync(ct);
            }
        }

        await _notifier.BroadcastInventoryChangedAsync(
            "ReturnDispositioned",
            nameof(ReturnOrder),
            rma.Id.ToString(),
            $"RMA {rma.RmaNumber} dispositioned as {rma.Status}",
            ct: ct);

        return Ok(new { rma.Id, rma.RmaNumber, Status = rma.Status.ToString(), rma.SapReturnDocNumber });
    }
}
