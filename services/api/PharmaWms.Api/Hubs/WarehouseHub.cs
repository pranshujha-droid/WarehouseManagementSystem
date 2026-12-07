using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace PharmaWms.Api.Hubs;

[Authorize]
public sealed class WarehouseHub : Hub
{
}
