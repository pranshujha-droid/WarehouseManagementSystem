using System.ClientModel;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenAI;
using PharmaWms.Agents.Options;
using PharmaWms.Agents.Tools;
using PharmaWms.Agents.Workflows;

namespace PharmaWms.Agents;

public static class DependencyInjection
{
    public static IServiceCollection AddPharmaAgents(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<AiAgentOptions>(configuration.GetSection(AiAgentOptions.SectionName));

        services.AddSingleton<IChatClient>(sp =>
        {
            var opts = sp.GetRequiredService<IOptions<AiAgentOptions>>().Value;

            var neonGatewayBaseUrl = configuration["NEON_AI_GATEWAY_BASE_URL"];
            var neonGatewayToken = configuration["NEON_AI_GATEWAY_TOKEN"];
            if (!string.IsNullOrWhiteSpace(neonGatewayBaseUrl) && !string.IsNullOrWhiteSpace(neonGatewayToken))
            {
                var endpoint = neonGatewayBaseUrl.TrimEnd('/') + "/v1";
                var openAi = new OpenAIClient(
                    new ApiKeyCredential(neonGatewayToken),
                    new OpenAIClientOptions { Endpoint = new Uri(endpoint) });

                return openAi.GetChatClient(opts.ModelId)
                    .AsIChatClient()
                    .AsBuilder()
                    .UseFunctionInvocation()
                    .Build();
            }

            if (string.Equals(opts.Provider, "OpenAI", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(opts.ApiKey))
            {
                var clientOptions = new OpenAIClientOptions();
                if (!string.IsNullOrWhiteSpace(opts.Endpoint))
                    clientOptions.Endpoint = new Uri(opts.Endpoint);

                var openAi = new OpenAIClient(new ApiKeyCredential(opts.ApiKey), clientOptions);
                return openAi.GetChatClient(opts.ModelId)
                    .AsIChatClient()
                    .AsBuilder()
                    .UseFunctionInvocation()
                    .Build();
            }

            if (string.Equals(opts.Provider, "Ollama", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(opts.Endpoint))
            {
                var openAi = new OpenAIClient(
                    new ApiKeyCredential("ollama"),
                    new OpenAIClientOptions { Endpoint = new Uri(opts.Endpoint) });

                return openAi.GetChatClient(opts.ModelId)
                    .AsIChatClient()
                    .AsBuilder()
                    .UseFunctionInvocation()
                    .Build();
            }

            return new MockPharmaChatClient();
        });

        services.AddScoped<WarehouseTools>();
        services.AddScoped<PharmaAgentOrchestrator>();

        return services;
    }
}
