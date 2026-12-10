using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PharmaWms.Application.Common.Exceptions;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Application.DTOs;
using PharmaWms.Application.Services.Auth;

namespace PharmaWms.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class AuthController(
    IAuthService authService,
    ICurrentUserService currentUser) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request, CancellationToken ct)
        => Ok(await authService.LoginAsync(request, ct));

    [HttpPost("signup")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> Signup([FromBody] SignupRequest request, CancellationToken ct)
        => Ok(await authService.SignupAsync(request, ct));

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> Refresh([FromBody] RefreshTokenRequest request, CancellationToken ct)
        => Ok(await authService.RefreshAsync(request, ct));

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest? request, CancellationToken ct)
    {
        if (!Guid.TryParse(currentUser.UserId, out var userId))
            throw new UnauthorizedDomainException();

        await authService.LogoutAsync(userId, request?.RefreshToken, ct);
        return Ok(new { message = "Logged out successfully." });
    }

    [HttpPost("update-password")]
    [Authorize]
    public async Task<IActionResult> UpdatePassword([FromBody] UpdatePasswordRequest request, CancellationToken ct)
    {
        if (!Guid.TryParse(currentUser.UserId, out var userId))
            throw new UnauthorizedDomainException();

        await authService.UpdatePasswordAsync(userId, request, ct);
        return Ok(new { message = "Password updated successfully." });
    }

    [HttpPost("register")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<UserProfileDto>> Register([FromBody] RegisterUserRequest request, CancellationToken ct)
    {
        var created = await authService.RegisterAsync(request, ct);
        return CreatedAtAction(nameof(Me), created);
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserProfileDto>> Me(CancellationToken ct)
    {
        if (!Guid.TryParse(currentUser.UserId, out var userId))
            throw new UnauthorizedDomainException();

        return Ok(await authService.GetProfileAsync(userId, ct));
    }
}
