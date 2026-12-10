using PharmaWms.Domain.Enums;

namespace PharmaWms.Application.DTOs;

public record LoginRequest(string Username, string Password);

public record SignupRequest(
    string Username,
    string Email,
    string FullName,
    string Password,
    string Department);

public record RegisterUserRequest(
    string Username,
    string Email,
    string FullName,
    string Password,
    UserRole Role,
    string Department);

public record RefreshTokenRequest(string RefreshToken);

public record LogoutRequest(string? RefreshToken = null);

public record UpdatePasswordRequest(string CurrentPassword, string NewPassword);

public record AuthResponse(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAtUtc,
    UserProfileDto User);

public record UserProfileDto(
    Guid Id,
    string Username,
    string Email,
    string FullName,
    string Role,
    string Department,
    bool IsActive);

public record ESignatureVerificationDto(
    string Password,
    string Reason,
    string Meaning = "Approval");
