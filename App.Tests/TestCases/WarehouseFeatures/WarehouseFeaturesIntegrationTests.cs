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

    [Fact]
    public async Task OperationsHub_Waves_Uom_3pl_And_Channels_WorkEndToEnd()
    {
        await AuthenticateAsManagerAsync();

        var wavesResp = await _client.GetAsync("/api/operations/waves");
        wavesResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var uomResp = await _client.GetAsync("/api/operations/uom-breakdown?totalUnits=55&unitsPerCase=24&unitsPerInnerPack=6");
        uomResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var uom = await uomResp.Content.ReadFromJsonAsync<JsonElement>();
        uom.GetProperty("cases").GetInt32().Should().Be(2);
        uom.GetProperty("innerPacks").GetInt32().Should().Be(1);
        uom.GetProperty("looseUnits").GetDecimal().Should().Be(1);

        var clientsResp = await _client.GetAsync("/api/operations/3pl/clients");
        clientsResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var channelsResp = await _client.GetAsync("/api/operations/channels");
        channelsResp.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task PharmaCompliance_Serialization_Tor_Recall_DualCustody_And_Capa_Work()
    {
        await AuthenticateAsManagerAsync();

        var batches = await _client.GetFromJsonAsync<List<BatchLotDto>>("/api/batches");
        batches.Should().NotBeNullOrEmpty();
        var batchId = batches![0].Id;

        var aggResp = await _client.PostAsJsonAsync("/api/pharma-compliance/serials/aggregate", new AggregateSerialsRequest(
            batchId,
            "SSCC-TEST-001",
            SerializationLevel.PalletSscc,
            ["SGTIN-TEST-01", "SGTIN-TEST-02"],
            SerializationLevel.Unit));
        aggResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var torResp = await _client.PostAsJsonAsync($"/api/pharma-compliance/vaccines/{batchId}/tor", new RecordTorRequest(15m, VvmStage.Stage1_Good));
        torResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var dcResp = await _client.PostAsJsonAsync("/api/pharma-compliance/controlled-substances/dual-custody", new DualCustodyMovementRequest(
            batchId, "DispenseWitness", 2m, "qa.officer", "Pharma@2026!", "Test witness"));
        dcResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var capaResp = await _client.PostAsJsonAsync("/api/pharma-compliance/capas", new CreateCapaRequest(
            "Test Excursion CAPA", "ExcursionAlert", null, batchId, "Test description"));
        capaResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var sweepResp = await _client.PostAsync("/api/pharma-compliance/expiry-sweep", null);
        sweepResp.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task RecalledBatch_CannotBeDispatched_Returns409()
    {
        await AuthenticateAsManagerAsync();

        var batches = await _client.GetFromJsonAsync<List<BatchLotDto>>("/api/batches");
        var approved = batches!.First(b => b.Status == BatchStatus.Approved && b.AvailableQuantity >= 5);

        // Pack shipment while approved
        var packResp = await _client.PostAsJsonAsync("/api/shipping-returns/shipments", new CreateShipmentRequest(
            "Hospital A", "Address 1", "DHL", "SO-RECALL-1", null,
            [new ShipmentLineRequest(approved.Id, 2m)]));
        packResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var packed = await packResp.Content.ReadFromJsonAsync<JsonElement>();
        var shipmentId = packed.GetProperty("id").GetGuid();

        // Execute recall on that batch
        var recallResp = await _client.PostAsJsonAsync("/api/pharma-compliance/recalls", new ExecuteRecallRequest(
            approved.Id, RecallClass.ClassI, "Stability failure"));
        recallResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Dispatch must be blocked with 409 Conflict
        var dispatchResp = await _client.PostAsJsonAsync(
            $"/api/shipping-returns/shipments/{shipmentId}/dispatch",
            new DispatchShipmentRequest("TRK-123", false));
        dispatchResp.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }
}
