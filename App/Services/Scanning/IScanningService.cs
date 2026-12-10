using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Application.DTOs;

namespace PharmaWms.Application.Services.Scanning;

public interface IScanningService
{
    Task<ScanResolutionResult> ProcessScanAsync(ScanRequest request, string username, CancellationToken ct = default);
    Task<object> ProcessRfidBulkAsync(RfidBulkScanRequest request, string username, CancellationToken ct = default);
}
