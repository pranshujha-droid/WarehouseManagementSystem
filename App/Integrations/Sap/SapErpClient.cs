using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Domain.Attributes;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Infrastructure.Integrations;

[Service]
public sealed class SapErpClient : ISapErpClient
{
    private sealed record SapDocumentDescriptor(string MockPrefix, string ODataRelativePath);

    private static readonly IReadOnlyDictionary<SapDocumentType, SapDocumentDescriptor> DocumentDescriptors =
        new Dictionary<SapDocumentType, SapDocumentDescriptor>
        {
            [SapDocumentType.GoodsReceipt] = new("5000", "/API_MATERIAL_DOCUMENT_SRV/A_MaterialDocumentHeader"),
            [SapDocumentType.TransferPosting] = new("4900", "/API_MATERIAL_DOCUMENT_SRV/A_MaterialDocumentHeader"),
            [SapDocumentType.GoodsIssue] = new("4901", "/API_MATERIAL_DOCUMENT_SRV/A_MaterialDocumentHeader"),
            [SapDocumentType.OutboundDelivery] = new("8000", "/API_OUTBOUND_DELIVERY_SRV/A_OutbDeliveryHeader"),
            [SapDocumentType.ReturnDelivery] = new("8400", "/API_OUTBOUND_DELIVERY_SRV/A_OutbDeliveryHeader"),
            [SapDocumentType.VendorInvoice] = new("5100", "/API_SUPPLIERINVOICE_PROCESS_SRV/A_SupplierInvoice")
        };

    private readonly SapErpOptions _options;
    private readonly HttpClient _httpClient;
    private readonly ILogger<SapErpClient> _logger;

    public SapErpClient(
        IOptions<SapErpOptions> options,
        HttpClient httpClient,
        ILogger<SapErpClient> logger)
    {
        _options = options.Value;
        _httpClient = httpClient;
        _logger = logger;
    }

    public Task<(bool Connected, string Mode, string Endpoint, string CompanyCode, string PlantCode)> GetStatusAsync(
        CancellationToken ct = default)
    {
        var mode = _options.UseMock ? "Sandbox/Mock (S/4HANA OData Emulator)" : "Live SAP S/4HANA OData";
        return Task.FromResult((true, mode, _options.BaseUrl, _options.CompanyCode, _options.PlantCode));
    }

    public async Task<SapPostResult> PostDocumentAsync(
        SapDocumentType documentType,
        string localReference,
        object payload,
        CancellationToken ct = default)
    {
        var descriptor = DocumentDescriptors.TryGetValue(documentType, out var d)
            ? d
            : new SapDocumentDescriptor("9000", "/API_MATERIAL_DOCUMENT_SRV/A_MaterialDocumentHeader");

        var jsonPayload = JsonSerializer.Serialize(payload);

        if (_options.UseMock || string.IsNullOrWhiteSpace(_options.BaseUrl))
        {
            var sapDocNo = $"{descriptor.MockPrefix}{DateTime.UtcNow:HHmmss}{Random.Shared.Next(10, 99)}";
            var responseJson = JsonSerializer.Serialize(new
            {
                d = new
                {
                    SapDocumentNumber = sapDocNo,
                    DocumentType = documentType.ToString(),
                    CompanyCode = _options.CompanyCode,
                    Plant = _options.PlantCode,
                    ReferenceDocument = localReference,
                    PostingDate = DateTime.UtcNow.ToString("yyyy-MM-dd"),
                    Status = "POSTED"
                }
            });

            _logger.LogInformation(
                "SAP Mock Posted {DocType} for {Ref} -> SAP Doc {SapDocNo}",
                documentType, localReference, sapDocNo);

            return new SapPostResult(true, sapDocNo, responseJson);
        }

        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                _options.BaseUrl.TrimEnd('/') + descriptor.ODataRelativePath);
            request.Content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            if (!string.IsNullOrWhiteSpace(_options.ApiKeyOrToken))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKeyOrToken);
            }

            using var response = await _httpClient.SendAsync(request, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                return new SapPostResult(false, null, body, $"SAP HTTP {(int)response.StatusCode}: {response.ReasonPhrase}");
            }

            return new SapPostResult(true, $"SAP-{DateTime.UtcNow:yyyyMMddHHmmss}", body);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SAP OData call failed for {DocType} ({Ref})", documentType, localReference);
            return new SapPostResult(false, null, "{}", ex.Message);
        }
    }
}
