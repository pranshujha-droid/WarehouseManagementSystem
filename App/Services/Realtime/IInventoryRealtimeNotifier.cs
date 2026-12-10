namespace PharmaWms.Application.Common.Interfaces;

public interface IInventoryRealtimeNotifier
{
    Task BroadcastInventoryChangedAsync(
        string eventType,
        string entityName,
        string entityId,
        string summary,
        object? payload = null,
        CancellationToken ct = default);
}
