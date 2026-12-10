using Microsoft.EntityFrameworkCore;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Application.DTOs;
using PharmaWms.Domain.Attributes;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Application.Services;

[Service]
public sealed class MaterialScanResolver : IScanTargetResolver
{
    private readonly IAppDbContext _db;

    public MaterialScanResolver(IAppDbContext db) => _db = db;

    public int Priority => 3;

    public async Task<ScanResolutionResult?> TryResolveAsync(
        ParsedScanCode parsed,
        ScanRequest request,
        string username,
        CancellationToken ct)
    {
        var material = await _db.Materials
            .AsNoTracking()
            .FirstOrDefaultAsync(m =>
                m.Sku == parsed.RawCode ||
                m.Barcode == parsed.RawCode ||
                (parsed.ExtractedGtin != null && m.Barcode == parsed.ExtractedGtin), ct);

        if (material is null) return null;

        return new ScanResolutionResult(
            true,
            ScanEntityType.Material,
            material.Id,
            $"{material.Sku} - {material.Name}",
            new
            {
                material.Id,
                material.Sku,
                material.Name,
                RequiredStorage = material.RequiredStorage.ToString(),
                material.UnitOfMeasure,
                material.Barcode
            });
    }
}
