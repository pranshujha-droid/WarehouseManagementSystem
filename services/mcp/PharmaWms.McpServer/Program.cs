using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Infrastructure;
using PharmaWms.Infrastructure.Persistence;

NeonConnectionHelper.LoadDotEnv(Directory.GetCurrentDirectory());
NeonConnectionHelper.LoadDotEnv(AppContext.BaseDirectory);

var builder = Host.CreateApplicationBuilder(args);
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);

builder.Services.AddSingleton<ICurrentUserService, McpCurrentUserService>();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithToolsFromAssembly();

await builder.Build().RunAsync();

internal sealed class McpCurrentUserService : ICurrentUserService
{
    public string UserId => "mcp-server";
    public string Username => "mcp-server";
    public string Role => "McpService";
    public bool IsAuthenticated => true;
    public string? IpAddress => null;
}
