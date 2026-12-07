using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Application.DTOs;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class DashboardController : ControllerBase
{
    private readonly IAppDbContext _db;

    public DashboardController(IAppDbContext db)
    {
        _db = db;
    }

    [HttpGet("summary")]
    public async Task<ActionResult<DashboardSummaryDto>> GetSummary(CancellationToken ct)
    {
        var cutoff = DateTime.UtcNow.AddDays(30);

        var summary = new DashboardSummaryDto(
            TotalMaterials: await _db.Materials.CountAsync(m => m.IsActive, ct),
            TotalActiveBatches: await _db.BatchLots.CountAsync(b => b.AvailableQuantity > 0 && b.Status != BatchStatus.Exhausted, ct),
            QuarantineBatches: await _db.BatchLots.CountAsync(b => b.Status == BatchStatus.Quarantine, ct),
            ExpiringWithin30Days: await _db.BatchLots.CountAsync(b => b.AvailableQuantity > 0 && b.ExpiryDateUtc <= cutoff && b.Status == BatchStatus.Approved, ct),
            OpenExcursionAlerts: await _db.ExcursionAlerts.CountAsync(a => a.Status == "Open", ct),
            PendingPickOrders: await _db.PickOrders.CountAsync(p => p.Status == PickOrderStatus.Pending || p.Status == PickOrderStatus.Allocated, ct));

        return Ok(summary);
    }

    [HttpGet("zones")]
    public async Task<ActionResult<object>> GetZonesAndBins(CancellationToken ct)
    {
        var zones = await _db.StorageZones
            .Include(z => z.Bins)
            .AsNoTracking()
            .Select(z => new
            {
                z.Id,
                z.Code,
                z.Name,
                ZoneType = z.ZoneType.ToString(),
                StorageCondition = z.StorageCondition.ToString(),
                z.MinTempCelsius,
                z.MaxTempCelsius,
                z.MaxHumidityPercent,
                Bins = z.Bins.Select(b => new
                {
                    b.Id,
                    b.BinCode,
                    b.Aisle,
                    b.Rack,
                    b.Level,
                    b.MaxCapacityKg,
                    b.CurrentLoadKg,
                    b.IsLocked
                })
            })
            .ToListAsync(ct);

        return Ok(zones);
    }
}
