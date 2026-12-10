using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PharmaWms.Application.Common.Exceptions;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Application.DTOs;
using PharmaWms.Application.Services;
using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class PickingController : ControllerBase
{
    private readonly IAppDbContext _db;
    private readonly FefoAllocationService _fefo;
    private readonly ICurrentUserService _currentUser;
    private readonly IInventoryRealtimeNotifier _notifier;
    private readonly ISapSyncService _sapSync;

    public PickingController(
        IAppDbContext db,
        FefoAllocationService fefo,
        ICurrentUserService currentUser,
        IInventoryRealtimeNotifier notifier,
        ISapSyncService sapSync)
    {
        _db = db;
        _fefo = fefo;
        _currentUser = currentUser;
        _notifier = notifier;
        _sapSync = sapSync;
    }

    [HttpGet("orders")]
    public async Task<ActionResult<object>> GetOrders(CancellationToken ct)
    {
        var orders = await _db.PickOrders
            .Include(o => o.Lines).ThenInclude(l => l.Material)
            .Include(o => o.Lines).ThenInclude(l => l.AllocatedBatch).ThenInclude(b => b!.StorageBin)
            .AsNoTracking()
            .OrderByDescending(o => o.CreatedAtUtc)
            .Take(50)
            .Select(o => new
            {
                o.Id,
                o.OrderNumber,
                o.ProductionBatchRef,
                o.Destination,
                Status = o.Status.ToString(),
                o.RequiredByUtc,
                o.CreatedAtUtc,
                Lines = o.Lines
                    .OrderBy(l => l.AllocatedBatch != null && l.AllocatedBatch.StorageBin != null ? l.AllocatedBatch.StorageBin.BinCode : "ZZZ")
                    .Select(l => new
                    {
                        l.Id,
                        MaterialSku = l.Material.Sku,
                        MaterialName = l.Material.Name,
                        l.RequestedQuantity,
                        l.PickedQuantity,
                        AllocatedBatchNumber = l.AllocatedBatch != null ? l.AllocatedBatch.BatchNumber : null,
                        BinCode = l.AllocatedBatch != null && l.AllocatedBatch.StorageBin != null ? l.AllocatedBatch.StorageBin.BinCode : null,
                        BatchExpiryUtc = l.AllocatedBatch != null ? (DateTime?)l.AllocatedBatch.ExpiryDateUtc : null
                    })
            })
            .ToListAsync(ct);

        return Ok(orders);
    }

    [HttpPost("orders")]
    [Authorize(Roles = "WarehouseOperator,WarehouseManager,Admin")]
    public async Task<ActionResult<object>> CreateFefoPickOrder([FromBody] CreatePickOrderRequest req, CancellationToken ct)
    {
        if (req.Lines.Count == 0)
            throw new DomainException("Pick order must contain at least one line.", "EMPTY_PICK_ORDER");

        var orderNumber = $"PICK-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}";
        var order = new PickOrder
        {
            OrderNumber = orderNumber,
            ProductionBatchRef = req.ProductionBatchRef.Trim(),
            Destination = req.Destination.Trim(),
            RequiredByUtc = req.RequiredByUtc,
            Status = PickOrderStatus.Allocated
        };

        _db.PickOrders.Add(order);

        var now = DateTime.UtcNow;
        foreach (var lineReq in req.Lines)
        {
            var batches = await _db.BatchLots
                .Include(b => b.StorageBin)
                .Where(b => b.MaterialId == lineReq.MaterialId)
                .ToListAsync(ct);

            var allocations = _fefo.Allocate(batches, lineReq.RequestedQuantity, now);

            foreach (var alloc in allocations)
            {
                var batch = batches.First(b => b.Id == alloc.BatchId);
                batch.AvailableQuantity -= alloc.AllocatedQuantity;
                batch.ReservedQuantity += alloc.AllocatedQuantity;

                _db.PickOrderLines.Add(new PickOrderLine
                {
                    PickOrder = order,
                    MaterialId = lineReq.MaterialId,
                    RequestedQuantity = alloc.AllocatedQuantity,
                    AllocatedBatchId = batch.Id
                });
            }
        }

        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetOrders), new { order.Id, order.OrderNumber, Status = order.Status.ToString() });
    }

    [HttpPost("orders/{id:guid}/complete")]
    [Authorize(Roles = "WarehouseOperator,WarehouseManager,Admin")]
    public async Task<ActionResult<object>> CompletePickOrder(Guid id, CancellationToken ct)
    {
        var order = await _db.PickOrders
            .Include(o => o.Lines)
            .FirstOrDefaultAsync(o => o.Id == id, ct)
            ?? throw new NotFoundDomainException(nameof(PickOrder), id);

        if (order.Status == PickOrderStatus.Completed)
            throw new DomainException("Pick order is already completed.", "ALREADY_COMPLETED");

        foreach (var line in order.Lines)
        {
            if (line.AllocatedBatchId is null) continue;
            var batch = await _db.BatchLots.FirstOrDefaultAsync(b => b.Id == line.AllocatedBatchId, ct);
            if (batch is null) continue;

            line.PickedQuantity = line.RequestedQuantity;
            batch.ReservedQuantity = Math.Max(0, batch.ReservedQuantity - line.RequestedQuantity);
            if (batch.AvailableQuantity <= 0 && batch.ReservedQuantity <= 0)
                batch.Status = BatchStatus.Exhausted;

            _db.InventoryMovements.Add(new InventoryMovement
            {
                BatchLotId = batch.Id,
                MovementType = MovementType.ProductionIssue,
                FromBinId = batch.StorageBinId,
                Quantity = line.RequestedQuantity,
                UnitOfMeasure = batch.UnitOfMeasure,
                ReferenceNumber = order.OrderNumber,
                PerformedBy = _currentUser.Username,
                Notes = $"Issued to {order.ProductionBatchRef} ({order.Destination})"
            });
        }

        order.Status = PickOrderStatus.Completed;
        await _db.SaveChangesAsync(ct);

        var sapLog = await _sapSync.SyncAsync(
            SapDocumentType.GoodsIssue,
            nameof(PickOrder),
            order.Id.ToString(),
            order.OrderNumber,
            new
            {
                order.OrderNumber,
                order.ProductionBatchRef,
                order.Destination,
                Lines = order.Lines.Select(l => new { l.MaterialId, l.PickedQuantity, l.AllocatedBatchId })
            },
            ct);

        await _notifier.BroadcastInventoryChangedAsync(
            "PickOrderCompleted",
            nameof(PickOrder),
            order.Id.ToString(),
            $"Pick order {order.OrderNumber} completed -> SAP {sapLog.SapDocumentNumber ?? "Pending"}",
            ct: ct);

        return Ok(new { order.Id, order.OrderNumber, Status = order.Status.ToString(), SapDocumentNumber = sapLog.SapDocumentNumber });
    }
}
