using PharmaWms.Application.DTOs;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Application.Common.Interfaces;

public sealed record ScanResolutionResult(
    bool Matched,
    ScanEntityType EntityType,
    Guid? EntityId,
    string? Label,
    object? Payload,
    string? ActionResult = null);

public interface IScanTargetResolver
{
    int Priority { get; }
    Task<ScanResolutionResult?> TryResolveAsync(
        ParsedScanCode parsed,
        ScanRequest request,
        string username,
        CancellationToken ct);
}
