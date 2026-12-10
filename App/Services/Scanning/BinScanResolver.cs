using Microsoft.EntityFrameworkCore;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Application.DTOs;
using PharmaWms.Domain.Attributes;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Application.Services;

[Service]
public sealed class BinScanResolver : IScanTargetResolver
{
    private readonly IAppDbContext _db;

    public BinScanResolver(IAppDbContext db) => _db = db;

    public int Priority => 2;

    public async Task<ScanResolutionResult?> TryResolveAsync(
        ParsedScanCode parsed,
        ScanRequest request,
        string username,
        CancellationToken ct)
    {
        var bin = await _db.StorageBins
            .Include(b => b.Zone)
            .Include(b => b.Batches)
            .FirstOrDefaultAsync(b =>
                b.BinCode == parsed.RawCode ||
                b.Barcode == parsed.RawCode ||
                b.RfidTagId == parsed.RawCode, ct);

        if (bin is null) return null;

        return new ScanResolutionResult(
            true,
            ScanEntityType.StorageBin,
            bin.Id,
            $"{bin.BinCode} ({bin.Zone.Code})",
            new
            {
                bin.Id,
                bin.BinCode,
                ZoneCode = bin.Zone.Code,
                ZoneName = bin.Zone.Name,
                bin.MaxCapacityKg,
                bin.CurrentLoadKg,
                bin.IsLocked,
                BatchCount = bin.Batches.Count
            });
    }
}
