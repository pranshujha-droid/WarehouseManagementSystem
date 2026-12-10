using Microsoft.EntityFrameworkCore;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Application.DTOs;
using PharmaWms.Domain.Attributes;
using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Application.Services.Scanning;

[Service]
public sealed class ScanningService(
    IAppDbContext db,
    IBarcodeRfidParser parser,
    IEnumerable<IScanTargetResolver> resolvers,
    IInventoryRealtimeNotifier notifier) : IScanningService
{
    public async Task<ScanResolutionResult> ProcessScanAsync(
        ScanRequest request,
        string username,
        CancellationToken ct = default)
    {
        var parsed = parser.Parse(request.Code);

        foreach (var resolver in resolvers.OrderBy(r => r.Priority))
        {
            var resolved = await resolver.TryResolveAsync(parsed, request, username, ct);
            if (resolved is not null)
            {
                db.ScanEvents.Add(new ScanEvent
                {
                    ScanType = request.ScanType,
                    Action = request.Action,
                    RawCode = parsed.RawCode,
                    ResolvedEntityType = resolved.EntityType,
                    ResolvedEntityId = resolved.EntityId,
                    ResolvedLabel = resolved.Label,
                    ReaderDeviceId = request.ReaderDeviceId ?? "WEB-SCANNER",
                    ScannedBy = username,
                    IsSuccess = true,
                    Notes = resolved.ActionResult
                });
                await db.SaveChangesAsync(ct);

                await notifier.BroadcastInventoryChangedAsync(
                    "BarcodeRfidScan",
                    resolved.EntityType.ToString(),
                    resolved.EntityId?.ToString() ?? string.Empty,
                    $"Scanned {resolved.Label} ({request.ScanType} / {request.Action})",
                    resolved.Payload,
                    ct);

                return resolved;
            }
        }

        db.ScanEvents.Add(new ScanEvent
        {
            ScanType = request.ScanType,
            Action = request.Action,
            RawCode = parsed.RawCode,
            ResolvedEntityType = ScanEntityType.None,
            ReaderDeviceId = request.ReaderDeviceId ?? "WEB-SCANNER",
            ScannedBy = username,
            IsSuccess = false,
            Notes = "Unrecognized barcode/RFID EPC"
        });
        await db.SaveChangesAsync(ct);

        return new ScanResolutionResult(false, ScanEntityType.None, null, null, null);
    }

    public async Task<object> ProcessRfidBulkAsync(
        RfidBulkScanRequest request,
        string username,
        CancellationToken ct = default)
    {
        var codes = request.EpcCodes.Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim()).Distinct().ToList();
        var matchedBatches = await db.BatchLots
            .Include(b => b.Material)
            .Include(b => b.StorageBin)
            .Where(b => b.RfidEpc != null && codes.Contains(b.RfidEpc))
            .ToListAsync(ct);

        foreach (var epc in codes)
        {
            var match = matchedBatches.FirstOrDefault(b => b.RfidEpc == epc);
            db.ScanEvents.Add(new ScanEvent
            {
                ScanType = ScanType.RfidEpc,
                Action = ScanAction.Lookup,
                RawCode = epc,
                ResolvedEntityType = match != null ? ScanEntityType.BatchLot : ScanEntityType.None,
                ResolvedEntityId = match?.Id,
                ResolvedLabel = match != null ? $"{match.BatchNumber} ({match.Material.Sku})" : null,
                ReaderDeviceId = request.ReaderDeviceId ?? "RFID-PORTAL-01",
                ScannedBy = username,
                IsSuccess = match != null,
                Notes = request.ZoneCode != null ? $"Portal read at {request.ZoneCode}" : "RFID bulk portal read"
            });
        }

        await db.SaveChangesAsync(ct);

        await notifier.BroadcastInventoryChangedAsync(
            "RfidPortalRead",
            nameof(ScanEvent),
            request.ReaderDeviceId ?? "RFID-PORTAL-01",
            $"RFID portal read {codes.Count} tags ({matchedBatches.Count} matched)",
            new { TotalRead = codes.Count, Matched = matchedBatches.Count },
            ct);

        return new
        {
            TotalTagsRead = codes.Count,
            MatchedCount = matchedBatches.Count,
            UnrecognizedEpcs = codes.Except(matchedBatches.Select(b => b.RfidEpc!)).ToList(),
            MatchedBatches = matchedBatches.Select(b => new
            {
                b.Id,
                b.BatchNumber,
                MaterialSku = b.Material.Sku,
                MaterialName = b.Material.Name,
                Status = b.Status.ToString(),
                b.AvailableQuantity,
                BinCode = b.StorageBin?.BinCode,
                b.RfidEpc
            })
        };
    }
}
