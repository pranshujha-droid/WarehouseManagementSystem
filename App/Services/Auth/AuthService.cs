using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PharmaWms.Application.Common.Exceptions;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Application.DTOs;
using PharmaWms.Domain.Attributes;
using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;
using PharmaWms.Infrastructure.Security;

namespace PharmaWms.Application.Services.Auth;

[Service]
public sealed class AuthService(
    IAppDbContext db,
    IPasswordHasher hasher,
    IJwtTokenService jwt,
    IOptions<JwtSettings> jwtSettings) : IAuthService
{
    private readonly JwtSettings _jwtSettings = jwtSettings.Value;

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username == request.Username, ct);
        if (user is null || !user.IsActive || !hasher.Verify(request.Password, user.PasswordHash))
        {
            db.AuditLogs.Add(new AuditLog
            {
                UserId = user?.Id.ToString() ?? "unknown",
                Username = request.Username,
                Action = AuditAction.LoginFailed,
                EntityName = nameof(AppUser),
                EntityId = user?.Id.ToString() ?? "none",
                Reason = "Invalid credentials or inactive account"
            });
            await db.SaveChangesAsync(ct);
            throw new UnauthorizedDomainException("Invalid username or password.");
        }

        user.LastLoginAtUtc = DateTime.UtcNow;
        var (accessToken, expiresAt) = jwt.GenerateAccessToken(user);
        var refreshTokenValue = jwt.GenerateRefreshToken();

        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            Token = refreshTokenValue,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenDays)
        });

        db.AuditLogs.Add(new AuditLog
        {
            UserId = user.Id.ToString(),
            Username = user.Username,
            Action = AuditAction.Login,
            EntityName = nameof(AppUser),
            EntityId = user.Id.ToString(),
            Reason = "Successful login"
        });

        await db.SaveChangesAsync(ct);

        return new AuthResponse(
            accessToken,
            refreshTokenValue,
            expiresAt,
            MapProfile(user));
    }

    public async Task<AuthResponse> SignupAsync(SignupRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 8)
            throw new DomainException("Password must be at least 8 characters long.", "WEAK_PASSWORD");

        var username = request.Username.Trim();
        var email = request.Email.Trim();

        if (await db.Users.AnyAsync(u => u.Username == username || u.Email == email, ct))
            throw new DomainException("Username or Email already exists.", "DUPLICATE_USER");

        var user = new AppUser
        {
            Username = username,
            Email = email,
            FullName = request.FullName.Trim(),
            PasswordHash = hasher.Hash(request.Password),
            Role = UserRole.WarehouseOperator, // Self-signup always defaults to least-privilege role
            Department = string.IsNullOrWhiteSpace(request.Department) ? "Warehouse Operations" : request.Department.Trim(),
            LastLoginAtUtc = DateTime.UtcNow
        };

        db.Users.Add(user);

        var (accessToken, expiresAt) = jwt.GenerateAccessToken(user);
        var refreshTokenValue = jwt.GenerateRefreshToken();

        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            Token = refreshTokenValue,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenDays)
        });

        db.AuditLogs.Add(new AuditLog
        {
            UserId = user.Id.ToString(),
            Username = user.Username,
            Action = AuditAction.Create,
            EntityName = nameof(AppUser),
            EntityId = user.Id.ToString(),
            Reason = "Self-service signup (WarehouseOperator)"
        });

        await db.SaveChangesAsync(ct);

        return new AuthResponse(accessToken, refreshTokenValue, expiresAt, MapProfile(user));
    }

    public async Task<AuthResponse> RefreshAsync(RefreshTokenRequest request, CancellationToken ct = default)
    {
        var existing = await db.RefreshTokens
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Token == request.RefreshToken, ct);

        if (existing is null || !existing.IsActive || !existing.User.IsActive)
            throw new UnauthorizedDomainException("Invalid or expired refresh token.");

        var (accessToken, expiresAt) = jwt.GenerateAccessToken(existing.User);
        var newRefreshToken = jwt.GenerateRefreshToken();

        existing.RevokedAtUtc = DateTime.UtcNow;
        existing.ReplacedByToken = newRefreshToken;

        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = existing.UserId,
            Token = newRefreshToken,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenDays)
        });

        await db.SaveChangesAsync(ct);

        return new AuthResponse(
            accessToken,
            newRefreshToken,
            expiresAt,
            MapProfile(existing.User));
    }

    public async Task LogoutAsync(Guid userId, string? refreshToken, CancellationToken ct = default)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return;

        var now = DateTime.UtcNow;
        var tokensQuery = db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAtUtc == null);

        if (!string.IsNullOrWhiteSpace(refreshToken))
            tokensQuery = tokensQuery.Where(t => t.Token == refreshToken);

        var tokensToRevoke = await tokensQuery.ToListAsync(ct);
        foreach (var token in tokensToRevoke)
        {
            token.RevokedAtUtc = now;
        }

        db.AuditLogs.Add(new AuditLog
        {
            UserId = user.Id.ToString(),
            Username = user.Username,
            Action = AuditAction.Logout,
            EntityName = nameof(AppUser),
            EntityId = user.Id.ToString(),
            Reason = "User signed out and refresh token(s) revoked"
        });

        await db.SaveChangesAsync(ct);
    }

    public async Task UpdatePasswordAsync(Guid userId, UpdatePasswordRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 8)
            throw new DomainException("New password must be at least 8 characters long.", "WEAK_PASSWORD");

        if (request.CurrentPassword == request.NewPassword)
            throw new DomainException("New password must be different from the current password.", "SAME_PASSWORD");

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundDomainException(nameof(AppUser), userId);

        if (!hasher.Verify(request.CurrentPassword, user.PasswordHash))
            throw new UnauthorizedDomainException("Current password is incorrect.");

        user.PasswordHash = hasher.Hash(request.NewPassword);

        // Revoke all active refresh tokens upon password change
        var activeTokens = await db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAtUtc == null)
            .ToListAsync(ct);

        var now = DateTime.UtcNow;
        foreach (var token in activeTokens)
        {
            token.RevokedAtUtc = now;
        }

        db.AuditLogs.Add(new AuditLog
        {
            UserId = user.Id.ToString(),
            Username = user.Username,
            Action = AuditAction.PasswordChanged,
            EntityName = nameof(AppUser),
            EntityId = user.Id.ToString(),
            Reason = "User updated password (active refresh tokens revoked)"
        });

        await db.SaveChangesAsync(ct);
    }

    public async Task<UserProfileDto> RegisterAsync(RegisterUserRequest request, CancellationToken ct = default)
    {
        if (await db.Users.AnyAsync(u => u.Username == request.Username || u.Email == request.Email, ct))
            throw new DomainException("Username or Email already exists.", "DUPLICATE_USER");

        var user = new AppUser
        {
            Username = request.Username.Trim(),
            Email = request.Email.Trim(),
            FullName = request.FullName.Trim(),
            PasswordHash = hasher.Hash(request.Password),
            Role = request.Role,
            Department = request.Department.Trim()
        };

        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        return MapProfile(user);
    }

    public async Task<UserProfileDto> GetProfileAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundDomainException(nameof(AppUser), userId);

        return MapProfile(user);
    }

    private static UserProfileDto MapProfile(AppUser user) =>
        new(user.Id, user.Username, user.Email, user.FullName, user.Role.ToString(), user.Department, user.IsActive);
}
