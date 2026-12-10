using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class InventoryController : ControllerBase
{
    private readonly IAppDbContext _db;

    public InventoryController(IAppDbContext db)
    {
        _db = db;
    }

    [HttpGet("live")]
    public async Task<ActionResult<object>> GetLiveInventory(CancellationToken ct)
    {
        var materials = await _db.Materials
            .Include(m => m.Batches).ThenInclude(b => b.StorageBin).ThenInclude(bin => bin!.Zone)
            .AsNoTracking()
            .Where(m => m.IsActive)
            .OrderBy(m => m.Sku)
            .ToListAsync(ct);

        var items = materials.Select(m =>
        {
            var approvedQty = m.Batches.Where(b => b.Status == BatchStatus.Approved).Sum(b => b.AvailableQuantity);
            var reservedQty = m.Batches.Where(b => b.Status == BatchStatus.Approved).Sum(b => b.ReservedQuantity);
            var quarantineQty = m.Batches.Where(b => b.Status is BatchStatus.Quarantine or BatchStatus.QcTesting).Sum(b => b.AvailableQuantity);

            return new
            {
                m.Id,
                m.Sku,
                m.Name,
                MaterialType = m.Type.ToString(),
                RequiredStorage = m.RequiredStorage.ToString(),
                m.UnitOfMeasure,
                m.Barcode,
                m.SapMaterialNumber,
                m.MinStockLevel,
                m.ReorderPoint,
                ApprovedAvailable = approvedQty,
                ReservedQuantity = reservedQty,
                QuarantineQuantity = quarantineQty,
                IsLowStock = approvedQty <= m.ReorderPoint,
                ActiveBatches = m.Batches
                    .Where(b => b.AvailableQuantity > 0 || b.ReservedQuantity > 0)
                    .OrderBy(b => b.ExpiryDateUtc)
                    .Select(b => new
                    {
                        b.Id,
                        b.BatchNumber,
                        Status = b.Status.ToString(),
                        b.AvailableQuantity,
                        b.ReservedQuantity,
                        b.ExpiryDateUtc,
                        b.Barcode,
                        b.RfidEpc,
                        BinCode = b.StorageBin?.BinCode,
                        ZoneCode = b.StorageBin?.Zone?.Code
                    })
            };
        });

        return Ok(items);
    }

    [HttpGet("bins")]
    public async Task<ActionResult<object>> GetBins(CancellationToken ct)
    {
        var bins = await _db.StorageBins
            .Include(b => b.Zone)
            .Include(b => b.Batches)
            .AsNoTracking()
            .OrderBy(b => b.Zone.Code)
            .ThenBy(b => b.BinCode)
            .Select(b => new
            {
                b.Id,
                b.BinCode,
                ZoneCode = b.Zone.Code,
                ZoneName = b.Zone.Name,
                ZoneType = b.Zone.ZoneType.ToString(),
                StorageCondition = b.Zone.StorageCondition.ToString(),
                b.Aisle,
                b.Rack,
                b.Level,
                b.MaxCapacityKg,
                b.CurrentLoadKg,
                UtilizationPercent = b.MaxCapacityKg > 0 ? Math.Round((b.CurrentLoadKg / b.MaxCapacityKg) * 100m, 1) : 0m,
                b.IsLocked,
                b.Barcode,
                b.RfidTagId,
                BatchCount = b.Batches.Count(x => x.AvailableQuantity > 0 || x.ReservedQuantity > 0)
            })
            .ToListAsync(ct);

        return Ok(bins);
    }

    [HttpGet("movements")]
    public async Task<ActionResult<object>> GetMovements([FromQuery] int take = 50, CancellationToken ct = default)
    {
        var movements = await _db.InventoryMovements
            .Include(m => m.BatchLot).ThenInclude(b => b.Material)
            .AsNoTracking()
            .OrderByDescending(m => m.PerformedAtUtc)
            .Take(Math.Clamp(take, 1, 200))
            .Select(m => new
            {
                m.Id,
                MovementType = m.MovementType.ToString(),
                BatchNumber = m.BatchLot.BatchNumber,
                MaterialSku = m.BatchLot.Material.Sku,
                MaterialName = m.BatchLot.Material.Name,
                m.FromBinId,
                m.ToBinId,
                m.Quantity,
                m.UnitOfMeasure,
                m.ReferenceNumber,
                m.PerformedBy,
                m.PerformedAtUtc,
                m.Notes
            })
            .ToListAsync(ct);

        return Ok(movements);
    }
}
