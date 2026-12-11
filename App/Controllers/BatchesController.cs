using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using PharmaWms.Api.Hubs;
using PharmaWms.Application.Common.Exceptions;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Application.DTOs;
using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class BatchesController : ControllerBase
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IPasswordHasher _hasher;
    private readonly IHubContext<WarehouseHub> _hub;

    public BatchesController(
        IAppDbContext db,
        ICurrentUserService currentUser,
        IPasswordHasher hasher,
        IHubContext<WarehouseHub> hub)
    {
        _db = db;
        _currentUser = currentUser;
        _hasher = hasher;
        _hub = hub;
    }

    [HttpGet]
    public async Task<ActionResult<List<BatchLotDto>>> GetAll(
        [FromQuery] string? status = null,
        [FromQuery] string? search = null,
        CancellationToken ct = default)
    {
        var q = _db.BatchLots
            .Include(b => b.Material)
            .Include(b => b.StorageBin)
            .ThenInclude(bin => bin!.Zone)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<BatchStatus>(status, true, out var parsed))
            q = q.Where(b => b.Status == parsed);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            q = q.Where(b => b.BatchNumber.ToLower().Contains(term)
                          || b.Material.Sku.ToLower().Contains(term)
                          || b.Material.Name.ToLower().Contains(term));
        }

        var list = await q
            .OrderBy(b => b.ExpiryDateUtc)
            .Select(b => new BatchLotDto(
                b.Id,
                b.BatchNumber,
                b.SupplierLotNumber,
                b.MaterialId,
                b.Material.Sku,
                b.Material.Name,
                b.StorageBinId,
                b.StorageBin != null ? b.StorageBin.BinCode : null,
                b.StorageBin != null ? b.StorageBin.Zone.Name : null,
                b.InitialQuantity,
                b.AvailableQuantity,
                b.ReservedQuantity,
                b.UnitOfMeasure,
                b.Status,
                b.ManufacturedDateUtc,
                b.ExpiryDateUtc,
                b.CoaReference))
            .ToListAsync(ct);

        return Ok(list);
    }

    [HttpGet("{id:guid}/genealogy")]
    public async Task<ActionResult<object>> GetGenealogy(Guid id, CancellationToken ct)
    {
        var batch = await _db.BatchLots
            .Include(b => b.Material)
            .Include(b => b.Movements)
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == id, ct)
            ?? throw new NotFoundDomainException(nameof(BatchLot), id);

        var eSigns = await _db.ESignatures
            .AsNoTracking()
            .Where(e => e.EntityName == nameof(BatchLot) && e.EntityId == id)
            .OrderByDescending(e => e.SignedAtUtc)
            .ToListAsync(ct);

        var pickRefs = await _db.PickOrderLines
            .Include(l => l.PickOrder)
            .AsNoTracking()
            .Where(l => l.AllocatedBatchId == id)
            .Select(l => new
            {
                l.PickOrder.OrderNumber,
                l.PickOrder.ProductionBatchRef,
                l.PickOrder.Destination,
                l.RequestedQuantity,
                l.PickedQuantity,
                Status = l.PickOrder.Status.ToString()
            })
            .ToListAsync(ct);

        return Ok(new
        {
            batch.Id,
            batch.BatchNumber,
            batch.SupplierLotNumber,
            Material = new { batch.Material.Sku, batch.Material.Name },
            Status = batch.Status.ToString(),
            batch.InitialQuantity,
            batch.AvailableQuantity,
            batch.ExpiryDateUtc,
            Movements = batch.Movements.OrderByDescending(m => m.PerformedAtUtc),
            ESignatures = eSigns,
            ProductionIssues = pickRefs
        });
    }

    /// <summary>
    /// 21 CFR Part 11 E-Signature gated QA Disposition (Release, Hold, Reject).
    /// </summary>
    [HttpPost("{id:guid}/disposition")]
    [Authorize(Roles = "QaOfficer,Admin")]
    public async Task<ActionResult<object>> QaDisposition(
        Guid id,
        [FromBody] QaDispositionRequest req,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.ESignature.Reason))
            throw new DomainException("21 CFR Part 11 requires a non-empty reason for electronic signature.", "ESIGN_REASON_REQUIRED");

        if (!Guid.TryParse(_currentUser.UserId, out var userId))
            throw new UnauthorizedDomainException();

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new UnauthorizedDomainException();

        if (!_hasher.Verify(req.ESignature.Password, user.PasswordHash))
            throw new UnauthorizedDomainException("Electronic signature password verification failed.");

        var batch = await _db.BatchLots
            .Include(b => b.Material)
            .Include(b => b.StorageBin)
            .FirstOrDefaultAsync(b => b.Id == id, ct)
            ?? throw new NotFoundDomainException(nameof(BatchLot), id);

        var eSign = ESignatureRecord.Create(
            user,
            $"QA_{req.Action}",
            nameof(BatchLot),
            batch.Id,
            req.ESignature.Meaning,
            req.ESignature.Reason,
            _currentUser.IpAddress);
        _db.ESignatures.Add(eSign);

        batch.ApplyQaDisposition(req.Action, req.Notes, eSign.Id);

        var fromBinId = batch.StorageBinId;
        if (req.TargetBinId.HasValue)
        {
            var targetBin = await _db.StorageBins.Include(b => b.Zone).FirstOrDefaultAsync(b => b.Id == req.TargetBinId.Value, ct)
                ?? throw new NotFoundDomainException(nameof(StorageBin), req.TargetBinId.Value);
            if (targetBin.IsLocked || !targetBin.HasCapacityFor(batch.AvailableQuantity))
                throw new DomainException($"Target bin {targetBin.BinCode} is locked or lacks capacity.", "INVALID_TARGET_BIN");
            batch.StorageBin?.ReleaseLoad(batch.AvailableQuantity);
            targetBin.AllocateLoad(batch.AvailableQuantity);
            batch.StorageBinId = targetBin.Id;
        }
        else if (batch.Status == BatchStatus.Approved)
        {
            var approvedBin = await _db.StorageBins
                .Include(b => b.Zone)
                .FirstOrDefaultAsync(b => b.Zone.ZoneType == ZoneType.ApprovedStorage && !b.IsLocked, ct);
            if (approvedBin is not null)
            {
                batch.StorageBin?.ReleaseLoad(batch.AvailableQuantity);
                approvedBin.AllocateLoad(batch.AvailableQuantity);
                batch.StorageBinId = approvedBin.Id;
            }
        }

        if (batch.StorageBinId != fromBinId)
        {
            _db.InventoryMovements.Add(new InventoryMovement
            {
                BatchLotId = batch.Id,
                MovementType = MovementType.Putaway,
                FromBinId = fromBinId,
                ToBinId = batch.StorageBinId,
                Quantity = batch.AvailableQuantity,
                UnitOfMeasure = batch.UnitOfMeasure,
                ReferenceNumber = $"QA-{eSign.Id.ToString()[..8]}",
                PerformedBy = user.Username,
                Notes = $"QA Disposition: {batch.Status}"
            });
        }

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = user.Id.ToString(),
            Username = user.Username,
            Action = AuditAction.ESignature,
            EntityName = nameof(BatchLot),
            EntityId = batch.Id.ToString(),
            Reason = $"{req.Action}: {req.ESignature.Reason}"
        });

        await _db.SaveChangesAsync(ct);

        await _hub.Clients.All.SendAsync("BatchDispositioned", new
        {
            batch.Id,
            batch.BatchNumber,
            Status = batch.Status.ToString(),
            SignedBy = user.FullName
        }, ct);

        return Ok(new
        {
            batch.Id,
            batch.BatchNumber,
            Status = batch.Status.ToString(),
            ESignatureId = eSign.Id,
            SignedBy = user.FullName,
            eSign.SignedAtUtc
        });
    }
}
