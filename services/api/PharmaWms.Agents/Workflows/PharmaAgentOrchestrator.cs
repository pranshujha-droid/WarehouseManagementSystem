using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using PharmaWms.Agents.Tools;

namespace PharmaWms.Agents.Workflows;

public record AgentChatResponse(string AgentName, string Reply, DateTime TimestampUtc);

public sealed class PharmaAgentOrchestrator
{
    private readonly IChatClient _chatClient;
    private readonly WarehouseTools _tools;

    public PharmaAgentOrchestrator(IChatClient chatClient, WarehouseTools tools)
    {
        _chatClient = chatClient;
        _tools = tools;
    }

    /// <summary>
    /// Interactive Inventory & Traceability Copilot powered by Microsoft Agent Framework (ChatClientAgent).
    /// </summary>
    public async Task<AgentChatResponse> AskCopilotAsync(string userPrompt, CancellationToken ct = default)
    {
        AIAgent copilot = new ChatClientAgent(
            _chatClient,
            new ChatClientAgentOptions
            {
                Name = "PharmaInventoryCopilot",
                ChatOptions = new ChatOptions
                {
                    Instructions = """
                        You are the PharmaWMS Inventory & GxP Copilot.
                        Use the provided warehouse tools to answer questions about batches, expiry risks, FEFO pick plans, and SOPs.
                        CRITICAL GxP GUARDRAIL: Never claim to have released, approved, rejected, or adjusted inventory.
                        State clearly when a human QA Officer e-signature or Operator confirmation is required.
                        """,
                    Tools = _tools.AsAITools()
                }
            });

        var result = await copilot.RunAsync(userPrompt, cancellationToken: ct);
        return new AgentChatResponse("PharmaInventoryCopilot", result.ToString(), DateTime.UtcNow);
    }

    /// <summary>
    /// Multi-agent sequential workflow (Triage Analyst -> QA Compliance Reviewer) using MAF AgentWorkflowBuilder.
    /// </summary>
    public async Task<AgentChatResponse> RunExcursionTriageWorkflowAsync(
        string zoneCode,
        decimal recordedTempCelsius,
        string allowedRange,
        CancellationToken ct = default)
    {
        AIAgent triageAnalyst = new ChatClientAgent(
            _chatClient,
            new ChatClientAgentOptions
            {
                Name = "ExcursionTriageAnalyst",
                ChatOptions = new ChatOptions
                {
                    Instructions = """
                        You are a Cold-Chain Excursion Triage Analyst.
                        Check open excursion alerts, affected batches, and relevant ColdChain SOPs using your tools,
                        then produce a concise technical impact assessment.
                        """,
                    Tools = _tools.AsAITools()
                }
            });

        AIAgent qaReviewer = new ChatClientAgent(
            _chatClient,
            new ChatClientAgentOptions
            {
                Name = "QaComplianceReviewer",
                ChatOptions = new ChatOptions
                {
                    Instructions = """
                        You are a Pharma QA Compliance Reviewer.
                        Review the triage analyst's findings and format a structured CAPA / QA Action Checklist
                        reminding the QA Officer that placing batches OnHold or Releasing requires a 21 CFR Part 11 e-signature.
                        """
                }
            });

        var workflow = AgentWorkflowBuilder.BuildSequential(
            "ExcursionTriageWorkflow",
            new AIAgent[] { triageAnalyst, qaReviewer });
        var prompt = $"Zone {zoneCode} recorded {recordedTempCelsius}°C (allowed range: {allowedRange}). Assess impact and draft QA triage checklist.";

        var workflowAgent = workflow.AsAgent(name: "ExcursionTriageWorkflow");
        var response = await workflowAgent.RunAsync(prompt, cancellationToken: ct);

        return new AgentChatResponse("ExcursionTriageWorkflow", response.ToString(), DateTime.UtcNow);
    }
}
