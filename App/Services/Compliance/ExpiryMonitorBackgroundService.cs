using PharmaWms.Application.Services.Compliance;

namespace PharmaWms.Api.Services;

public sealed class ExpiryMonitorBackgroundService(
    IServiceScopeFactory scopeFactory,
    ILogger<ExpiryMonitorBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var compliance = scope.ServiceProvider.GetRequiredService<IPharmaComplianceService>();
                await compliance.RunExpiryAndRetestSweepAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "ExpiryMonitorBackgroundService sweep skipped or failed.");
            }

            await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
        }
    }
}
