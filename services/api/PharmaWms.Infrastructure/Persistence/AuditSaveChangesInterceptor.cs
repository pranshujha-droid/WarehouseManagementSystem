using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Domain.Common;
using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Infrastructure.Persistence;

/// <summary>
/// Automatically captures 21 CFR Part 11 compliant immutable audit logs for all entity mutations.
/// </summary>
public sealed class AuditSaveChangesInterceptor : SaveChangesInterceptor
{
    private readonly ICurrentUserService _currentUser;

    public AuditSaveChangesInterceptor(ICurrentUserService currentUser)
    {
        _currentUser = currentUser;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
        {
            ApplyAuditing(eventData.Context);
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        if (eventData.Context is not null)
        {
            ApplyAuditing(eventData.Context);
        }

        return base.SavingChanges(eventData, result);
    }

    private void ApplyAuditing(DbContext context)
    {
        var utcNow = DateTime.UtcNow;
        var userId = _currentUser.IsAuthenticated ? _currentUser.UserId : "system";
        var username = _currentUser.IsAuthenticated ? _currentUser.Username : "system";

        var auditEntries = new List<AuditLog>();

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.Entity is AuditLog or RefreshToken || entry.State is EntityState.Detached or EntityState.Unchanged)
                continue;

            if (entry.Entity is AuditableEntity auditable)
            {
                if (entry.State == EntityState.Added)
                {
                    auditable.CreatedAtUtc = utcNow;
                    auditable.CreatedBy = username;
                }
                else if (entry.State == EntityState.Modified)
                {
                    auditable.UpdatedAtUtc = utcNow;
                    auditable.UpdatedBy = username;
                }
            }

            var action = entry.State switch
            {
                EntityState.Added => AuditAction.Create,
                EntityState.Modified => AuditAction.Update,
                EntityState.Deleted => AuditAction.Delete,
                _ => AuditAction.Update
            };

            var entityId = GetPrimaryKey(entry);
            var (oldValues, newValues) = SerializeChanges(entry);

            auditEntries.Add(new AuditLog
            {
                TimestampUtc = utcNow,
                UserId = userId,
                Username = username,
                Action = action,
                EntityName = entry.Entity.GetType().Name,
                EntityId = entityId,
                OldValuesJson = oldValues,
                NewValuesJson = newValues
            });
        }

        if (auditEntries.Count > 0)
        {
            context.Set<AuditLog>().AddRange(auditEntries);
        }
    }

    private static string GetPrimaryKey(EntityEntry entry)
    {
        var pk = entry.Properties.FirstOrDefault(p => p.Metadata.IsPrimaryKey());
        return pk?.CurrentValue?.ToString() ?? string.Empty;
    }

    private static (string? OldJson, string? NewJson) SerializeChanges(EntityEntry entry)
    {
        var oldDict = new Dictionary<string, object?>();
        var newDict = new Dictionary<string, object?>();

        foreach (var prop in entry.Properties)
        {
            var name = prop.Metadata.Name;
            // Never log password hashes or embedding vectors in audit trail
            if (name is "PasswordHash" or "Embedding")
                continue;

            switch (entry.State)
            {
                case EntityState.Added:
                    newDict[name] = prop.CurrentValue;
                    break;
                case EntityState.Deleted:
                    oldDict[name] = prop.OriginalValue;
                    break;
                case EntityState.Modified when prop.IsModified:
                    oldDict[name] = prop.OriginalValue;
                    newDict[name] = prop.CurrentValue;
                    break;
            }
        }

        return (
            oldDict.Count > 0 ? JsonSerializer.Serialize(oldDict) : null,
            newDict.Count > 0 ? JsonSerializer.Serialize(newDict) : null
        );
    }
}
