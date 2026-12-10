using Microsoft.AspNetCore.SignalR;
using PharmaWms.Api.Hubs;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Domain.Attributes;

namespace PharmaWms.Api.Services;

[Service]
public sealed class InventoryRealtimeNotifier : IInventoryRealtimeNotifier
{
    private readonly IHubContext<WarehouseHub> _hubContext;

    public InventoryRealtimeNotifier(IHubContext<WarehouseHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public async Task BroadcastInventoryChangedAsync(
        string eventType,
        string entityName,
        string entityId,
        string summary,
        object? payload = null,
        CancellationToken ct = default)
    {
        await _hubContext.Clients.All.SendAsync("WarehouseEvent", new
        {
            eventType,
            entityName,
            entityId,
            summary,
            payload,
            timestampUtc = DateTime.UtcNow
        }, ct);
    }
}
