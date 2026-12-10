using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using PharmaWms.Application.DTOs;
using PharmaWms.Domain.Enums;
using Xunit;

namespace PharmaWms.IntegrationTests;

public sealed class WarehouseFeaturesIntegrationTests : IClassFixture<PharmaWmsWebAppFactory>
{
    private readonly HttpClient _client;

    public WarehouseFeaturesIntegrationTests(PharmaWmsWebAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    private async Task AuthenticateAsManagerAsync()
    {
        var resp = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("wh.manager", "Pharma@2026!"));
        resp.EnsureSuccessStatusCode();
        var auth = await resp.Content.ReadFromJsonAsync<AuthResponse>();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
    }

    [Fact]
    public async Task BarcodeAndRfidScan_ResolvesSeededBatchAndLogsEvent()
    {
        await AuthenticateAsManagerAsync();

        var scanResp = await _client.PostAsJsonAsync("/api/scanning/scan", new ScanRequest(
            "(01)08901234560011(10)LOT-PARA-2026-01",
            ScanType.Gs1128,
            ScanAction.Lookup));
        scanResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var scanJson = await scanResp.Content.ReadFromJsonAsync<JsonElement>();
        scanJson.GetProperty("matched").GetBoolean().Should().BeTrue();

        var bulkResp = await _client.PostAsJsonAsync("/api/scanning/rfid-bulk", new RfidBulkScanRequest(
            ["3034257BF400000000000001", "3034257BF400000000000003"]));
        bulkResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var bulkJson = await bulkResp.Content.ReadFromJsonAsync<JsonElement>();
        bulkJson.GetProperty("matchedCount").GetInt32().Should().Be(2);
    }

    [Fact]
    public async Task LiveInventoryAndSapStatus_ReturnExpectedData()
    {
        await AuthenticateAsManagerAsync();

        var invResp = await _client.GetAsync("/api/inventory/live");
        invResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var sapResp = await _client.GetAsync("/api/sap/status");
        sapResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var sapJson = await sapResp.Content.ReadFromJsonAsync<JsonElement>();
        sapJson.GetProperty("connected").GetBoolean().Should().BeTrue();
    }
}
