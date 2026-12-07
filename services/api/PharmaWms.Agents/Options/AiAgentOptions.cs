namespace PharmaWms.Agents.Options;

public sealed class AiAgentOptions
{
    public const string SectionName = "AiAgents";
    public string Provider { get; set; } = "Mock"; // OpenAI | Ollama | Mock
    public string ModelId { get; set; } = "gpt-4o-mini";
    public string? ApiKey { get; set; }
    public string? Endpoint { get; set; } // e.g., http://localhost:11434/v1 for Ollama or Azure OpenAI endpoint
}
