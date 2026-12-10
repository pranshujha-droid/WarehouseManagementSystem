namespace PharmaWms.Infrastructure.Integrations.Neon;

public sealed record NeonServiceCheck(
    bool Configured,
    bool Reachable,
    string Endpoint,
    string Details);

public sealed record NeonStatusResponse(
    NeonServiceCheck Postgres,
    NeonServiceCheck Auth,
    NeonServiceCheck AiGateway,
    NeonServiceCheck Realtime);

public sealed record SealedQueryResponse(
    string RealtimeUrl,
    string Token,
    string Sql,
    DateTime ExpiresAtUtc);

public interface INeonIntegrationService
{
    Task<NeonStatusResponse> GetStatusAsync(CancellationToken ct = default);
    SealedQueryResponse SealLiveQuery(string queryKey);
}
