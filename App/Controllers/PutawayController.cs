using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PharmaWms.Application.Common.Exceptions;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Application.DTOs;
using PharmaWms.Application.Services.Putaway;
using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class PutawayController : ControllerBase
{
    private readonly IAppDbContext _db;
    private readonly ISmartPutawayService _putaway;
    private readonly ICurrentUserService _currentUser;
    private readonly IInventoryRealtimeNotifier _notifier;
    private readonly ISapSyncService _sapSync;

    public PutawayController(
        IAppDbContext db,
        ISmartPutawayService putaway,
        ICurrentUserService currentUser,
        IInventoryRealtimeNotifier notifier,
        ISapSyncService sapSync)
    {
        _db = db;
        _putaway = putaway;
        _currentUser = currentUser;
        _notifier = notifier;
        _sapSync = sapSync;
    }

    [HttpGet("pending")]
    public async Task<ActionResult<object>> GetPendingPutaway(CancellationToken ct)
    {
        var batches = await _db.BatchLots
            .Include(b => b.Material)
            .Include(b => b.StorageBin).ThenInclude(bin => bin!.Zone)
            .AsNoTracking()
            .Where(b => b.AvailableQuantity > 0 &&
                        (b.StorageBinId == null ||
                         (b.Status == BatchStatus.Approved && b.StorageBin!.Zone.ZoneType == ZoneType.ReceivingQuarantine)))
            .OrderBy(b => b.ExpiryDateUtc)
            .Select(b => new
            {
                b.Id,
                b.BatchNumber,
                MaterialSku = b.Material.Sku,
                MaterialName = b.Material.Name,
                RequiredStorage = b.Material.RequiredStorage.ToString(),
                b.Material.IsControlledSubstance,
                Status = b.Status.ToString(),
                b.AvailableQuantity,
                b.UnitOfMeasure,
                CurrentBinCode = b.StorageBin != null ? b.StorageBin.BinCode : null,
                CurrentZone = b.StorageBin != null ? b.StorageBin.Zone.Code : null
            })
            .ToListAsync(ct);

        return Ok(batches);
    }

    [HttpGet("recommend/{batchLotId:guid}")]
    public async Task<ActionResult<object>> RecommendBins(Guid batchLotId, CancellationToken ct)
    {
        var batch = await _db.BatchLots
            .Include(b => b.Material)
            .Include(b => b.StorageBin)
            .FirstOrDefaultAsync(b => b.Id == batchLotId, ct)
            ?? throw new NotFoundDomainException(nameof(BatchLot), batchLotId);

        var allBins = await _db.StorageBins
            .Include(b => b.Zone)
            .Include(b => b.Batches)
            .ToListAsync(ct);

        var recommendations = _putaway.RecommendBins(batch, allBins);
        return Ok(recommendations);
    }

    [HttpPost("execute")]
    [Authorize(Roles = "WarehouseOperator,WarehouseManager,Admin")]
    public async Task<ActionResult<object>> ExecutePutaway([FromBody] ExecutePutawayRequest req, CancellationToken ct)
    {
        var batch = await _db.BatchLots
            .Include(b => b.Material)
            .Include(b => b.StorageBin)
            .FirstOrDefaultAsync(b => b.Id == req.BatchLotId, ct)
            ?? throw new NotFoundDomainException(nameof(BatchLot), req.BatchLotId);

        var targetBin = await _db.StorageBins
            .Include(b => b.Zone)
            .FirstOrDefaultAsync(b => b.Id == req.TargetBinId, ct)
            ?? throw new NotFoundDomainException(nameof(StorageBin), req.TargetBinId);

        var movement = _putaway.ExecutePutaway(batch, targetBin, _currentUser.Username, req.Notes);
        _db.InventoryMovements.Add(movement);
        await _db.SaveChangesAsync(ct);

        var sapLog = await _sapSync.SyncAsync(
            SapDocumentType.TransferPosting,
            nameof(BatchLot),
            batch.Id.ToString(),
            batch.BatchNumber,
            new
            {
                Batch = batch.BatchNumber,
                Material = batch.Material.SapMaterialNumber ?? batch.Material.Sku,
                TargetBin = targetBin.BinCode,
                TargetZone = targetBin.Zone.Code,
                Quantity = movement.Quantity
            },
            ct);

        await _notifier.BroadcastInventoryChangedAsync(
            "PutawayCompleted",
            nameof(BatchLot),
            batch.Id.ToString(),
            $"Batch {batch.BatchNumber} put away to {targetBin.BinCode} (SAP: {sapLog.SapDocumentNumber ?? "Pending"})",
            new { batch.BatchNumber, TargetBin = targetBin.BinCode, sapLog.SapDocumentNumber },
            ct);

        return Ok(new
        {
            batch.Id,
            batch.BatchNumber,
            TargetBinCode = targetBin.BinCode,
            ZoneCode = targetBin.Zone.Code,
            SapDocumentNumber = sapLog.SapDocumentNumber
        });
    }

    [HttpPost("transfer")]
    [Authorize(Roles = "WarehouseOperator,WarehouseManager,Admin")]
    public async Task<ActionResult<object>> BinTransfer([FromBody] BinTransferRequest req, CancellationToken ct)
    {
        var batch = await _db.BatchLots
            .Include(b => b.Material)
            .Include(b => b.StorageBin)
            .FirstOrDefaultAsync(b => b.Id == req.BatchLotId, ct)
            ?? throw new NotFoundDomainException(nameof(BatchLot), req.BatchLotId);

        var targetBin = await _db.StorageBins
            .Include(b => b.Zone)
            .FirstOrDefaultAsync(b => b.Id == req.TargetBinId, ct)
            ?? throw new NotFoundDomainException(nameof(StorageBin), req.TargetBinId);

        var movement = _putaway.ExecutePutaway(batch, targetBin, _currentUser.Username, req.Reason ?? "Bin transfer");
        _db.InventoryMovements.Add(movement);
        await _db.SaveChangesAsync(ct);

        await _notifier.BroadcastInventoryChangedAsync(
            "BinTransfer",
            nameof(BatchLot),
            batch.Id.ToString(),
            $"Transferred {batch.BatchNumber} to {targetBin.BinCode}",
            ct: ct);

        return Ok(new { batch.BatchNumber, TargetBinCode = targetBin.BinCode });
    }
}
