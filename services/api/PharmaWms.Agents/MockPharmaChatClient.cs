using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace PharmaWms.Agents;

/// <summary>
/// Deterministic fallback IChatClient used when Provider="Mock" (e.g. local dev without API key or CI harness).
/// </summary>
public sealed class MockPharmaChatClient : IChatClient
{
    public ChatClientMetadata Metadata => new("MockPharmaChatClient", new Uri("http://localhost"), "mock-pharma-v1");

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var lastUserText = messages.LastOrDefault(m => m.Role == ChatRole.User)?.Text ?? string.Empty;

        string reply;
        if (lastUserText.Contains("excursion", StringComparison.OrdinalIgnoreCase)
            || lastUserText.Contains("cold", StringComparison.OrdinalIgnoreCase)
            || lastUserText.Contains("triage", StringComparison.OrdinalIgnoreCase)
            || lastUserText.Contains("°C", StringComparison.OrdinalIgnoreCase))
        {
            reply = "[Mock MAF QA Triage] Per SOP-WH-012 (Cold Chain Excursion Management), any temperature outside 2-8°C requires immediate Quarantine/OnHold of affected Cold Storage batches and QA Officer review with 21 CFR Part 11 e-signature.";
        }
        else if (lastUserText.Contains("fefo", StringComparison.OrdinalIgnoreCase)
                 || lastUserText.Contains("pick", StringComparison.OrdinalIgnoreCase))
        {
            reply = "[Mock MAF Inventory Copilot] Per SOP-WH-005, FEFO allocation prioritizes Approved, non-expired batches with the earliest ExpiryDateUtc first. Operator confirmation is required before committing a Pick Order.";
        }
        else if (lastUserText.Contains("release", StringComparison.OrdinalIgnoreCase)
                 || lastUserText.Contains("approve", StringComparison.OrdinalIgnoreCase))
        {
            reply = "[Mock MAF Guardrail] GxP Guardrail: AI agents cannot release or approve Quarantine batches directly. A QA Officer must perform QA Disposition with a 21 CFR Part 11 electronic signature.";
        }
        else
        {
            reply = $"[Mock MAF Copilot] Received query: '{lastUserText}'. Configure AiAgents:Provider=OpenAI (or Ollama) with an API key to enable live LLM tool-calling.";
        }

        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, reply)));
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var response = await GetResponseAsync(messages, options, cancellationToken);
        yield return new ChatResponseUpdate(ChatRole.Assistant, response.Text);
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose() { }
}
