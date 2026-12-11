using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Domain.Attributes;
using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Infrastructure.Integrations;

[Service]
public sealed class SapSyncService(
    IAppDbContext db,
    ISapErpClient sapClient,
    IOptions<SapErpOptions> options) : ISapSyncService
{
    private readonly SapErpOptions _options = options.Value;

    public async Task<SapSyncLog> SyncAsync(
        SapDocumentType docType,
        string localEntityName,
        string localEntityId,
        string localReference,
        object payload,
        CancellationToken ct = default)
    {
        var existingSynced = await db.SapSyncLogs
            .FirstOrDefaultAsync(l =>
                l.DocumentType == docType &&
                l.LocalReference == localReference &&
                l.Status == SapSyncStatus.Synced, ct);

        if (existingSynced is not null)
            return existingSynced;

        var log = new SapSyncLog
        {
            DocumentType = docType,
            LocalEntityName = localEntityName,
            LocalEntityId = localEntityId,
            LocalReference = localReference,
            SapCompanyCode = _options.CompanyCode,
            SapPlantCode = _options.PlantCode,
            PayloadJson = JsonSerializer.Serialize(payload),
            Status = SapSyncStatus.Pending
        };

        db.SapSyncLogs.Add(log);

        var result = await sapClient.PostDocumentAsync(docType, localReference, payload, ct);
        log.ResponseJson = result.ResponseJson;
        if (result.Success)
        {
            log.Status = SapSyncStatus.Synced;
            log.SapDocumentNumber = result.SapDocumentNumber;
            log.SyncedAtUtc = DateTime.UtcNow;
        }
        else
        {
            log.Status = SapSyncStatus.Failed;
            log.ErrorMessage = result.ErrorMessage;
        }

        await db.SaveChangesAsync(ct);
        return log;
    }
}
