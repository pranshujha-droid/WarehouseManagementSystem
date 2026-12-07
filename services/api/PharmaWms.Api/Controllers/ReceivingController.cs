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
[Route("api/[controller]")]
[Authorize]
public sealed class ReceivingController : ControllerBase
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public ReceivingController(IAppDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    [HttpGet("grns")]
    public async Task<ActionResult<object>> GetGrns(CancellationToken ct)
    {
        var grns = await _db.GoodsReceiptNotes
            .Include(g => g.Lines)
            .ThenInclude(l => l.Material)
            .AsNoTracking()
            .OrderByDescending(g => g.ReceivedAtUtc)
            .Take(50)
            .Select(g => new
            {
                g.Id,
                g.GrnNumber,
                g.SupplierName,
                g.PurchaseOrderNumber,
                g.CarrierName,
                g.ReceivedAtUtc,
                Status = g.Status.ToString(),
                Lines = g.Lines.Select(l => new
                {
                    l.Id,
                    MaterialSku = l.Material.Sku,
                    MaterialName = l.Material.Name,
                    l.SupplierLotNumber,
                    l.ReceivedQuantity,
                    l.UnitOfMeasure,
                    l.ExpiryDateUtc,
                    l.CreatedBatchId
                })
            })
            .ToListAsync(ct);

        return Ok(grns);
    }

    [HttpPost("grns")]
    [Authorize(Roles = "WarehouseOperator,WarehouseManager,Admin")]
    public async Task<ActionResult<object>> ReceiveGrn([FromBody] ReceiveGrnRequest req, CancellationToken ct)
    {
        if (req.Lines.Count == 0)
            throw new DomainException("GRN must contain at least one line item.", "EMPTY_GRN");

        var defaultQuarantineBin = await _db.StorageBins
            .Include(b => b.Zone)
            .FirstOrDefaultAsync(b => b.Zone.ZoneType == ZoneType.ReceivingQuarantine, ct);

        var grnNumber = $"GRN-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}";
        var grn = new GoodsReceiptNote
        {
            GrnNumber = grnNumber,
            SupplierName = req.SupplierName.Trim(),
            PurchaseOrderNumber = req.PurchaseOrderNumber.Trim(),
            CarrierName = req.CarrierName?.Trim(),
            PackingSlipNumber = req.PackingSlipNumber?.Trim(),
            Notes = req.Notes?.Trim(),
            Status = GrnStatus.ReceivedInQuarantine
        };

        _db.GoodsReceiptNotes.Add(grn);

        var createdBatches = new List<string>();
        foreach (var lineReq in req.Lines)
        {
            var material = await _db.Materials.FirstOrDefaultAsync(m => m.Id == lineReq.MaterialId, ct)
                ?? throw new NotFoundDomainException(nameof(Material), lineReq.MaterialId);

            if (lineReq.ReceivedQuantity <= 0)
                throw new DomainException("Received quantity must be greater than zero.", "INVALID_QUANTITY");

            var binId = lineReq.QuarantineBinId ?? defaultQuarantineBin?.Id;
            var batchNumber = $"LOT-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}";

            var batch = new BatchLot
            {
                BatchNumber = batchNumber,
                SupplierLotNumber = lineReq.SupplierLotNumber.Trim(),
                MaterialId = material.Id,
                StorageBinId = binId,
                GrnId = grn.Id,
                InitialQuantity = lineReq.ReceivedQuantity,
                AvailableQuantity = lineReq.ReceivedQuantity,
                UnitOfMeasure = material.UnitOfMeasure,
                Status = BatchStatus.Quarantine, // GxP rule: all receipts start in Quarantine
                ManufacturedDateUtc = DateTime.SpecifyKind(lineReq.ManufacturedDateUtc, DateTimeKind.Utc),
                ExpiryDateUtc = DateTime.SpecifyKind(lineReq.ExpiryDateUtc, DateTimeKind.Utc),
                CoaReference = lineReq.CoaDocumentUrl
            };

            _db.BatchLots.Add(batch);

            _db.GoodsReceiptLines.Add(new GoodsReceiptLine
            {
                Grn = grn,
                MaterialId = material.Id,
                SupplierLotNumber = lineReq.SupplierLotNumber.Trim(),
                ReceivedQuantity = lineReq.ReceivedQuantity,
                UnitOfMeasure = material.UnitOfMeasure,
                ManufacturedDateUtc = batch.ManufacturedDateUtc,
                ExpiryDateUtc = batch.ExpiryDateUtc,
                CoaDocumentUrl = lineReq.CoaDocumentUrl,
                CreatedBatchId = batch.Id
            });

            _db.InventoryMovements.Add(new InventoryMovement
            {
                BatchLot = batch,
                MovementType = MovementType.Receipt,
                ToBinId = binId,
                Quantity = lineReq.ReceivedQuantity,
                UnitOfMeasure = material.UnitOfMeasure,
                ReferenceNumber = grnNumber,
                PerformedBy = _currentUser.Username,
                Notes = "Initial receipt into Quarantine"
            });

            createdBatches.Add(batchNumber);
        }

        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetGrns), new
        {
            grn.Id,
            grn.GrnNumber,
            Status = grn.Status.ToString(),
            CreatedBatches = createdBatches
        });
    }
}
