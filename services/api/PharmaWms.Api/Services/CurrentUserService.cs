using System.Security.Claims;
using PharmaWms.Application.Common.Interfaces;

namespace PharmaWms.Api.Services;

public sealed class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated ?? false;

    public string UserId =>
        User?.FindFirstValue(ClaimTypes.NameIdentifier) ?? "system";

    public string Username =>
        User?.FindFirstValue(ClaimTypes.Name) ?? "system";

    public string Role =>
        User?.FindFirstValue(ClaimTypes.Role) ?? "Anonymous";

    public string? IpAddress =>
        _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
}
