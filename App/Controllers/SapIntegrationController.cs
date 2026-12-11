using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PharmaWms.Application.Common.Exceptions;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Api.Controllers;

[ApiController]
[Route("api/sap")]
[Authorize]
public sealed class SapIntegrationController : ControllerBase
{
    private readonly IAppDbContext _db;
    private readonly ISapErpClient _sapClient;
    private readonly ISapSyncService _sapSync;

    public SapIntegrationController(IAppDbContext db, ISapErpClient sapClient, ISapSyncService sapSync)
    {
        _db = db;
        _sapClient = sapClient;
        _sapSync = sapSync;
    }

    [HttpGet("status")]
    public async Task<ActionResult<object>> GetStatus(CancellationToken ct)
    {
        var (connected, mode, endpoint, companyCode, plantCode) = await _sapClient.GetStatusAsync(ct);
        var syncedCount = await _db.SapSyncLogs.CountAsync(x => x.Status == SapSyncStatus.Synced, ct);
        var failedCount = await _db.SapSyncLogs.CountAsync(x => x.Status == SapSyncStatus.Failed, ct);

        return Ok(new
        {
            connected,
            mode,
            endpoint,
            companyCode,
            plantCode,
            syncedCount,
            failedCount
        });
    }

    [HttpGet("logs")]
    public async Task<ActionResult<object>> GetLogs([FromQuery] int take = 50, CancellationToken ct = default)
    {
        var logs = await _db.SapSyncLogs
            .AsNoTracking()
            .OrderByDescending(l => l.CreatedAtUtc)
            .Take(Math.Clamp(take, 1, 200))
            .Select(l => new
            {
                l.Id,
                DocumentType = l.DocumentType.ToString(),
                l.LocalEntityName,
                l.LocalEntityId,
                l.LocalReference,
                l.SapDocumentNumber,
                l.SapCompanyCode,
                l.SapPlantCode,
                Status = l.Status.ToString(),
                l.ErrorMessage,
                l.RetryCount,
                l.CreatedAtUtc,
                l.SyncedAtUtc
            })
            .ToListAsync(ct);

        return Ok(logs);
    }

    [HttpPost("logs/{id:guid}/retry")]
    [Authorize(Roles = "WarehouseManager,Admin")]
    public async Task<ActionResult<object>> RetryLog(Guid id, CancellationToken ct)
    {
        var log = await _db.SapSyncLogs.FirstOrDefaultAsync(l => l.Id == id, ct)
            ?? throw new NotFoundDomainException(nameof(SapSyncLog), id);

        if (log.Status == SapSyncStatus.Synced)
            throw new DomainException($"SAP log {log.LocalReference} is already synced.", "ALREADY_SYNCED");

        log.RetryCount++;
        object payloadObj = string.IsNullOrWhiteSpace(log.PayloadJson)
            ? new { }
            : JsonSerializer.Deserialize<JsonElement>(log.PayloadJson);
        var result = await _sapClient.PostDocumentAsync(log.DocumentType, log.LocalReference, payloadObj, ct);
        log.ResponseJson = result.ResponseJson;
        if (result.Success)
        {
            log.Status = SapSyncStatus.Synced;
            log.SapDocumentNumber = result.SapDocumentNumber;
            log.ErrorMessage = null;
            log.SyncedAtUtc = DateTime.UtcNow;
        }
        else
        {
            log.Status = SapSyncStatus.Failed;
            log.ErrorMessage = result.ErrorMessage;
        }

        await _db.SaveChangesAsync(ct);
        return Ok(new { log.Id, Status = log.Status.ToString(), log.SapDocumentNumber, log.ErrorMessage });
    }

    [HttpPost("sync-grn/{grnId:guid}")]
    [Authorize(Roles = "WarehouseOperator,WarehouseManager,Admin")]
    public async Task<ActionResult<object>> SyncGrn(Guid grnId, CancellationToken ct)
    {
        var grn = await _db.GoodsReceiptNotes
            .Include(g => g.Lines).ThenInclude(l => l.Material)
            .FirstOrDefaultAsync(g => g.Id == grnId, ct)
            ?? throw new NotFoundDomainException(nameof(GoodsReceiptNote), grnId);

        var log = await _sapSync.SyncAsync(
            SapDocumentType.GoodsReceipt,
            nameof(GoodsReceiptNote),
            grn.Id.ToString(),
            grn.GrnNumber,
            new
            {
                grn.GrnNumber,
                grn.PurchaseOrderNumber,
                grn.SupplierName,
                Lines = grn.Lines.Select(l => new
                {
                    Material = l.Material.SapMaterialNumber ?? l.Material.Sku,
                    l.ReceivedQuantity,
                    l.UnitOfMeasure,
                    l.SupplierLotNumber
                })
            },
            ct);

        return Ok(new { log.Id, Status = log.Status.ToString(), log.SapDocumentNumber });
    }
}
