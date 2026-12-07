using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Application.Services;
using PharmaWms.Domain.Enums;

namespace PharmaWms.McpServer.Tools;

[McpServerToolType]
public sealed class PharmaMcpTools
{
    private readonly IAppDbContext _db;
    private readonly FefoAllocationService _fefo;

    public PharmaMcpTools(IAppDbContext db, FefoAllocationService fefo)
    {
        _db = db;
        _fefo = fefo;
    }

    [McpServerTool(Name = "search_batches")]
    [Description("Search pharma batches by SKU, batch number, or status (Quarantine, Approved, OnHold, Rejected).")]
    public async Task<object> SearchBatchesAsync(
        [Description("Optional SKU or batch number query")] string? query = null,
        [Description("Optional status filter")] string? status = null,
        CancellationToken ct = default)
    {
        var q = _db.BatchLots.Include(b => b.Material).Include(b => b.StorageBin).AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim().ToLower();
            q = q.Where(b => b.BatchNumber.ToLower().Contains(term) || b.Material.Sku.ToLower().Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<BatchStatus>(status, true, out var parsed))
            q = q.Where(b => b.Status == parsed);

        return await q.OrderBy(b => b.ExpiryDateUtc).Take(25).Select(b => new
        {
            b.BatchNumber,
            MaterialSku = b.Material.Sku,
            MaterialName = b.Material.Name,
            Status = b.Status.ToString(),
            b.AvailableQuantity,
            b.UnitOfMeasure,
            BinCode = b.StorageBin != null ? b.StorageBin.BinCode : null,
            b.ExpiryDateUtc
        }).ToListAsync(ct);
    }

    [McpServerTool(Name = "get_expiring_stock")]
    [Description("List batches expiring within the specified number of days.")]
    public async Task<object> GetExpiringStockAsync(
        [Description("Days from today (default 30)")] int withinDays = 30,
        CancellationToken ct = default)
    {
        var cutoff = DateTime.UtcNow.AddDays(withinDays);
        return await _db.BatchLots
            .Include(b => b.Material)
            .AsNoTracking()
            .Where(b => b.AvailableQuantity > 0 && b.ExpiryDateUtc <= cutoff)
            .OrderBy(b => b.ExpiryDateUtc)
            .Select(b => new
            {
                b.BatchNumber,
                MaterialSku = b.Material.Sku,
                Status = b.Status.ToString(),
                b.AvailableQuantity,
                b.ExpiryDateUtc
            }).ToListAsync(ct);
    }

    [McpServerTool(Name = "get_excursion_alerts")]
    [Description("Fetch open cold-chain temperature excursion alerts.")]
    public async Task<object> GetExcursionAlertsAsync(CancellationToken ct = default)
    {
        return await _db.ExcursionAlerts
            .Include(a => a.Zone)
            .AsNoTracking()
            .Where(a => a.Status == "Open")
            .OrderByDescending(a => a.CreatedAtUtc)
            .Select(a => new
            {
                a.Id,
                ZoneCode = a.Zone.Code,
                Severity = a.Severity.ToString(),
                a.RecordedTempCelsius,
                a.AllowedRange,
                a.CreatedAtUtc
            }).ToListAsync(ct);
    }

    [McpServerTool(Name = "propose_fefo_pick")]
    [Description("Propose a FEFO picking plan for a material SKU without mutating inventory.")]
    public async Task<object> ProposeFefoPickAsync(
        [Description("Material SKU")] string materialSku,
        [Description("Requested quantity")] decimal requestedQuantity,
        CancellationToken ct = default)
    {
        var batches = await _db.BatchLots
            .Include(b => b.Material)
            .Include(b => b.StorageBin)
            .AsNoTracking()
            .Where(b => b.Material.Sku == materialSku)
            .ToListAsync(ct);

        return _fefo.Allocate(batches, requestedQuantity, DateTime.UtcNow);
    }
}
