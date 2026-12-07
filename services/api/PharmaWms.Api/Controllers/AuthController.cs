using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PharmaWms.Application.Common.Exceptions;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Application.DTOs;
using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;
using PharmaWms.Infrastructure.Security;

namespace PharmaWms.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class AuthController : ControllerBase
{
    private readonly IAppDbContext _db;
    private readonly IPasswordHasher _hasher;
    private readonly IJwtTokenService _jwt;
    private readonly ICurrentUserService _currentUser;
    private readonly JwtSettings _jwtSettings;

    public AuthController(
        IAppDbContext db,
        IPasswordHasher hasher,
        IJwtTokenService jwt,
        ICurrentUserService currentUser,
        IOptions<JwtSettings> jwtSettings)
    {
        _db = db;
        _hasher = hasher;
        _jwt = jwt;
        _currentUser = currentUser;
        _jwtSettings = jwtSettings.Value;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Username == request.Username, ct);
        if (user is null || !user.IsActive || !_hasher.Verify(request.Password, user.PasswordHash))
        {
            _db.AuditLogs.Add(new AuditLog
            {
                UserId = user?.Id.ToString() ?? "unknown",
                Username = request.Username,
                Action = AuditAction.LoginFailed,
                EntityName = nameof(AppUser),
                EntityId = user?.Id.ToString() ?? "none",
                Reason = "Invalid credentials or inactive account"
            });
            await _db.SaveChangesAsync(ct);
            throw new UnauthorizedDomainException("Invalid username or password.");
        }

        user.LastLoginAtUtc = DateTime.UtcNow;
        var (accessToken, expiresAt) = _jwt.GenerateAccessToken(user);
        var refreshTokenValue = _jwt.GenerateRefreshToken();

        _db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            Token = refreshTokenValue,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenDays)
        });

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = user.Id.ToString(),
            Username = user.Username,
            Action = AuditAction.Login,
            EntityName = nameof(AppUser),
            EntityId = user.Id.ToString(),
            Reason = "Successful login"
        });

        await _db.SaveChangesAsync(ct);

        return Ok(new AuthResponse(
            accessToken,
            refreshTokenValue,
            expiresAt,
            new UserProfileDto(user.Id, user.Username, user.Email, user.FullName, user.Role.ToString(), user.Department, user.IsActive)));
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> Refresh([FromBody] RefreshTokenRequest request, CancellationToken ct)
    {
        var existing = await _db.RefreshTokens
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Token == request.RefreshToken, ct);

        if (existing is null || !existing.IsActive || !existing.User.IsActive)
            throw new UnauthorizedDomainException("Invalid or expired refresh token.");

        var (accessToken, expiresAt) = _jwt.GenerateAccessToken(existing.User);
        var newRefreshToken = _jwt.GenerateRefreshToken();

        existing.RevokedAtUtc = DateTime.UtcNow;
        existing.ReplacedByToken = newRefreshToken;

        _db.RefreshTokens.Add(new RefreshToken
        {
            UserId = existing.UserId,
            Token = newRefreshToken,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenDays)
        });

        await _db.SaveChangesAsync(ct);

        return Ok(new AuthResponse(
            accessToken,
            newRefreshToken,
            expiresAt,
            new UserProfileDto(
                existing.User.Id,
                existing.User.Username,
                existing.User.Email,
                existing.User.FullName,
                existing.User.Role.ToString(),
                existing.User.Department,
                existing.User.IsActive)));
    }

    [HttpPost("register")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<UserProfileDto>> Register([FromBody] RegisterUserRequest request, CancellationToken ct)
    {
        if (await _db.Users.AnyAsync(u => u.Username == request.Username || u.Email == request.Email, ct))
            throw new DomainException("Username or Email already exists.", "DUPLICATE_USER");

        var user = new AppUser
        {
            Username = request.Username.Trim(),
            Email = request.Email.Trim(),
            FullName = request.FullName.Trim(),
            PasswordHash = _hasher.Hash(request.Password),
            Role = request.Role,
            Department = request.Department.Trim()
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(Me), new UserProfileDto(
            user.Id, user.Username, user.Email, user.FullName, user.Role.ToString(), user.Department, user.IsActive));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserProfileDto>> Me(CancellationToken ct)
    {
        if (!Guid.TryParse(_currentUser.UserId, out var userId))
            throw new UnauthorizedDomainException();

        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundDomainException(nameof(AppUser), userId);

        return Ok(new UserProfileDto(user.Id, user.Username, user.Email, user.FullName, user.Role.ToString(), user.Department, user.IsActive));
    }
}
