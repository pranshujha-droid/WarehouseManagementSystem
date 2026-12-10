using PharmaWms.Application.DTOs;

namespace PharmaWms.Application.Services.Auth;

public interface IAuthService
{
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task<AuthResponse> SignupAsync(SignupRequest request, CancellationToken ct = default);
    Task<AuthResponse> RefreshAsync(RefreshTokenRequest request, CancellationToken ct = default);
    Task LogoutAsync(Guid userId, string? refreshToken, CancellationToken ct = default);
    Task UpdatePasswordAsync(Guid userId, UpdatePasswordRequest request, CancellationToken ct = default);
    Task<UserProfileDto> RegisterAsync(RegisterUserRequest request, CancellationToken ct = default);
    Task<UserProfileDto> GetProfileAsync(Guid userId, CancellationToken ct = default);
}
