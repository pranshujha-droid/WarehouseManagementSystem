using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using PharmaWms.Domain.Attributes;
using PharmaWms.Infrastructure.Persistence;

namespace PharmaWms.Infrastructure.Integrations.Neon;

[Service]
public sealed class NeonIntegrationService(
    PharmaWmsDbContext db,
    IConfiguration config,
    HttpClient httpClient) : INeonIntegrationService
{
    private static readonly IReadOnlyDictionary<string, string> AllowedLiveQueries =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["batches"] = "SELECT \"Id\", \"BatchNumber\", \"Status\", \"AvailableQuantity\", \"ExpiryDateUtc\" FROM \"BatchLots\" ORDER BY \"ExpiryDateUtc\" ASC LIMIT 50",
            ["movements"] = "SELECT \"Id\", \"MovementType\", \"Quantity\", \"ReferenceNumber\", \"PerformedAtUtc\" FROM \"InventoryMovements\" ORDER BY \"PerformedAtUtc\" DESC LIMIT 50",
            ["alerts"] = "SELECT \"Id\", \"Severity\", \"RecordedTempCelsius\", \"Status\", \"CreatedAtUtc\" FROM \"ExcursionAlerts\" ORDER BY \"CreatedAtUtc\" DESC LIMIT 20"
        };

    public async Task<NeonStatusResponse> GetStatusAsync(CancellationToken ct = default)
    {
        var pgConfigured = !string.IsNullOrWhiteSpace(config["DATABASE_URL_POOLED"] ?? config["DATABASE_URL"] ?? config.GetConnectionString("DefaultConnection"));
        var pgReachable = false;
        var pgDetails = "Not configured";
        try
        {
            pgReachable = await db.Database.CanConnectAsync(ct);
            pgDetails = pgReachable ? "Connected (Npgsql + EF Core)" : "Connection failed";
        }
        catch (Exception ex)
        {
            pgDetails = ex.Message;
        }

        var authUrl = config["NEON_AUTH_BASE_URL"] ?? string.Empty;
        var authCheck = await ProbeHttpAsync(
            !string.IsNullOrWhiteSpace(authUrl),
            authUrl,
            string.IsNullOrWhiteSpace(authUrl) ? string.Empty : $"{authUrl.TrimEnd('/')}/ok",
            null,
            ct);

        var aiUrl = config["NEON_AI_GATEWAY_BASE_URL"] ?? string.Empty;
        var aiToken = config["NEON_AI_GATEWAY_TOKEN"];
        var aiCheck = await ProbeHttpAsync(
            !string.IsNullOrWhiteSpace(aiUrl) && !string.IsNullOrWhiteSpace(aiToken),
            aiUrl,
            string.IsNullOrWhiteSpace(aiUrl) ? string.Empty : $"{aiUrl.TrimEnd('/')}/v1/models",
            aiToken,
            ct);

        var rtUrl = config["NEON_REALTIME_URL"] ?? string.Empty;
        var rtSecret = config["NEON_REALTIME_SECRET"];
        var rtCheck = await ProbeHttpAsync(
            !string.IsNullOrWhiteSpace(rtUrl) && !string.IsNullOrWhiteSpace(rtSecret),
            rtUrl,
            rtUrl,
            null,
            ct);

        return new NeonStatusResponse(
            new NeonServiceCheck(pgConfigured, pgReachable, "neon-postgres (pooled + direct)", pgDetails),
            authCheck,
            aiCheck,
            rtCheck);
    }

    public SealedQueryResponse SealLiveQuery(string queryKey)
    {
        var rtUrl = config["NEON_REALTIME_URL"] ?? string.Empty;
        var secret = config["NEON_REALTIME_SECRET"] ?? string.Empty;
        var sql = AllowedLiveQueries.TryGetValue(queryKey, out var q)
            ? q
            : AllowedLiveQueries["batches"];

        var expiresAt = DateTime.UtcNow.AddMinutes(15);
        var payloadJson = JsonSerializer.Serialize(new { sql, exp = new DateTimeOffset(expiresAt).ToUnixTimeSeconds() });
        var payloadB64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(payloadJson));

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var sig = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(payloadB64)));

        return new SealedQueryResponse(rtUrl, $"{payloadB64}.{sig}", sql, expiresAt);
    }

    private async Task<NeonServiceCheck> ProbeHttpAsync(
        bool configured,
        string displayEndpoint,
        string probeUrl,
        string? bearerToken,
        CancellationToken ct)
    {
        if (!configured)
            return new NeonServiceCheck(false, false, displayEndpoint, "Not configured");

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, probeUrl);
            if (!string.IsNullOrWhiteSpace(bearerToken))
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);

            using var resp = await httpClient.SendAsync(req, ct);
            return new NeonServiceCheck(true, true, displayEndpoint, $"HTTP {(int)resp.StatusCode} ({resp.ReasonPhrase})");
        }
        catch (Exception ex)
        {
            return new NeonServiceCheck(true, false, displayEndpoint, ex.Message);
        }
    }
}
