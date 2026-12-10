using PharmaWms.Domain.Enums;

namespace PharmaWms.Application.Common.Interfaces;

public sealed record SapPostResult(
    bool Success,
    string? SapDocumentNumber,
    string ResponseJson,
    string? ErrorMessage = null);

public interface ISapErpClient
{
    Task<SapPostResult> PostDocumentAsync(
        SapDocumentType documentType,
        string localReference,
        object payload,
        CancellationToken ct = default);

    Task<(bool Connected, string Mode, string Endpoint, string CompanyCode, string PlantCode)> GetStatusAsync(
        CancellationToken ct = default);
}
