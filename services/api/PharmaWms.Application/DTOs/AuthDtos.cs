using PharmaWms.Domain.Enums;

namespace PharmaWms.Application.DTOs;

public record LoginRequest(string Username, string Password);

public record RegisterUserRequest(
    string Username,
    string Email,
    string FullName,
    string Password,
    UserRole Role,
    string Department);

public record RefreshTokenRequest(string RefreshToken);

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
