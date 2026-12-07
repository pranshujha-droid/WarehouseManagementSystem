using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Application.Services;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Agents.Tools;

/// <summary>
/// Read-only and proposal-only AI tools for Microsoft Agent Framework.
/// GxP Guardrail: No tool here can mutate QA status, release batches, or bypass 21 CFR Part 11 e-signatures.
/// </summary>
public sealed class WarehouseTools
{
    private readonly IAppDbContext _db;
    private readonly FefoAllocationService _fefo;

    public WarehouseTools(IAppDbContext db, FefoAllocationService fefo)
    {
        _db = db;
        _fefo = fefo;
    }

    public IList<AITool> AsAITools() =>
    [
        AIFunctionFactory.Create(SearchBatchesAsync),
        AIFunctionFactory.Create(GetExpiringBatchesAsync),
        AIFunctionFactory.Create(GetOpenExcursionAlertsAsync),
        AIFunctionFactory.Create(ProposeFefoPickPlanAsync),
        AIFunctionFactory.Create(SearchSopsAsync)
    ];

    [Description("Search pharma batches/lots by material SKU, batch number, or status (Quarantine, Approved, OnHold, Rejected).")]
    public async Task<object> SearchBatchesAsync(
        [Description("Optional search query for SKU or batch number")] string? query = null,
        [Description("Optional batch status filter")] string? status = null,
        CancellationToken ct = default)
    {
        var q = _db.BatchLots
            .Include(b => b.Material)
            .Include(b => b.StorageBin)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim().ToLower();
            q = q.Where(b => b.BatchNumber.ToLower().Contains(term)
                          || b.Material.Sku.ToLower().Contains(term)
                          || b.Material.Name.ToLower().Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<BatchStatus>(status, true, out var parsedStatus))
        {
            q = q.Where(b => b.Status == parsedStatus);
        }

        return await q.OrderBy(b => b.ExpiryDateUtc)
            .Take(20)
            .Select(b => new
            {
                b.BatchNumber,
                MaterialSku = b.Material.Sku,
                MaterialName = b.Material.Name,
                Status = b.Status.ToString(),
                b.AvailableQuantity,
                b.UnitOfMeasure,
                BinCode = b.StorageBin != null ? b.StorageBin.BinCode : null,
                b.ExpiryDateUtc
            })
            .ToListAsync(ct);
    }

    [Description("Find approved batches expiring within a given number of days (default 30).")]
    public async Task<object> GetExpiringBatchesAsync(
        [Description("Number of days from today")] int withinDays = 30,
        CancellationToken ct = default)
    {
        var cutoff = DateTime.UtcNow.AddDays(withinDays);
        return await _db.BatchLots
            .Include(b => b.Material)
            .AsNoTracking()
            .Where(b => b.AvailableQuantity > 0 && b.ExpiryDateUtc <= cutoff && b.Status != BatchStatus.Exhausted)
            .OrderBy(b => b.ExpiryDateUtc)
            .Select(b => new
            {
                b.BatchNumber,
                MaterialSku = b.Material.Sku,
                MaterialName = b.Material.Name,
                Status = b.Status.ToString(),
                b.AvailableQuantity,
                b.UnitOfMeasure,
                b.ExpiryDateUtc
            })
            .ToListAsync(ct);
    }

    [Description("Get open cold-chain or environmental temperature excursion alerts.")]
    public async Task<object> GetOpenExcursionAlertsAsync(CancellationToken ct = default)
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
                ZoneName = a.Zone.Name,
                Severity = a.Severity.ToString(),
                a.RecordedTempCelsius,
                a.AllowedRange,
                a.CreatedAtUtc
            })
            .ToListAsync(ct);
    }

    [Description("Propose a FEFO (First-Expired, First-Out) picking plan for a material SKU and requested quantity. Proposal only; does not reserve stock.")]
    public async Task<object> ProposeFefoPickPlanAsync(
        [Description("Material SKU, e.g. API-PARA-001")] string materialSku,
        [Description("Quantity needed")] decimal requestedQuantity,
        CancellationToken ct = default)
    {
        var batches = await _db.BatchLots
            .Include(b => b.Material)
            .Include(b => b.StorageBin)
            .AsNoTracking()
            .Where(b => b.Material.Sku == materialSku)
            .ToListAsync(ct);

        if (batches.Count == 0)
            return new { Error = $"No batches found for SKU '{materialSku}'." };

        var suggestions = _fefo.Allocate(batches, requestedQuantity, DateTime.UtcNow);
        return new
        {
            MaterialSku = materialSku,
            RequestedQuantity = requestedQuantity,
            Note = "Proposal only. Operator confirmation required to create Pick Order.",
            Allocations = suggestions
        };
    }

    [Description("Search Standard Operating Procedures (SOPs) by keyword for QA, ColdChain, or Operations guidance.")]
    public async Task<object> SearchSopsAsync(
        [Description("Keyword or topic, e.g. excursion, quarantine, FEFO")] string keyword,
        CancellationToken ct = default)
    {
        var term = keyword.Trim().ToLower();
        return await _db.SopDocuments
            .AsNoTracking()
            .Where(s => s.Title.ToLower().Contains(term)
                     || s.Content.ToLower().Contains(term)
                     || s.Category.ToLower().Contains(term))
            .Select(s => new { s.Code, s.Title, s.Category, s.Version, s.Content })
            .ToListAsync(ct);
    }
}
