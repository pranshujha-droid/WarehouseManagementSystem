using PharmaWms.Domain.Common;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Domain.Entities;

public class AppUser : AuditableEntity
{
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.WarehouseOperator;
    public string Department { get; set; } = "Warehouse";
    public bool IsActive { get; set; } = true;
    public DateTime? LastLoginAtUtc { get; set; }

    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
    public ICollection<ESignatureRecord> ESignatures { get; set; } = new List<ESignatureRecord>();
}

public class RefreshToken : BaseEntity
{
    public Guid UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public string Token { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? RevokedAtUtc { get; set; }
    public string? ReplacedByToken { get; set; }

    public bool IsExpired => DateTime.UtcNow >= ExpiresAtUtc;
    public bool IsRevoked => RevokedAtUtc != null;
    public bool IsActive => !IsRevoked && !IsExpired;
}

/// <summary>
/// 21 CFR Part 11 compliant electronic signature record for GxP-critical actions.
/// </summary>
public class ESignatureRecord : BaseEntity
{
    public Guid UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public string SignerUsername { get; set; } = string.Empty;
    public string SignerFullName { get; set; } = string.Empty;
    public string SignerRole { get; set; } = string.Empty;
    public string ActionName { get; set; } = string.Empty;
    public string EntityName { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Meaning { get; set; } = "Approval"; // Approval, Verification, Rejection
    public DateTime SignedAtUtc { get; set; } = DateTime.UtcNow;
    public string? IpAddress { get; set; }

    public static ESignatureRecord Create(
        AppUser signer,
        string actionName,
        string entityName,
        Guid entityId,
        string meaning,
        string reason,
        string? ipAddress = null) => new()
        {
            UserId = signer.Id,
            SignerUsername = signer.Username,
            SignerFullName = signer.FullName,
            SignerRole = signer.Role.ToString(),
            ActionName = actionName,
            EntityName = entityName,
            EntityId = entityId,
            Meaning = meaning,
            Reason = reason.Trim(),
            IpAddress = ipAddress
        };
}
