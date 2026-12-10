using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Application.Common.Interfaces;

public interface ISapSyncService
{
    Task<SapSyncLog> SyncAsync(
        SapDocumentType docType,
        string localEntityName,
        string localEntityId,
        string localReference,
        object payload,
        CancellationToken ct = default);
}
