using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PharmaWms.Agents.Workflows;

namespace PharmaWms.Api.Controllers;

public record CopilotChatRequest(string Prompt);
public record ExcursionTriageRequest(string ZoneCode, decimal RecordedTempCelsius, string AllowedRange);

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class AgentsController : ControllerBase
{
    private readonly PharmaAgentOrchestrator _orchestrator;

    public AgentsController(PharmaAgentOrchestrator orchestrator)
    {
        _orchestrator = orchestrator;
    }

    [HttpPost("copilot/chat")]
    public async Task<ActionResult<AgentChatResponse>> Chat([FromBody] CopilotChatRequest req, CancellationToken ct)
    {
        var response = await _orchestrator.AskCopilotAsync(req.Prompt, ct);
        return Ok(response);
    }

    [HttpPost("workflows/excursion-triage")]
    [Authorize(Roles = "QaOfficer,QcAnalyst,WarehouseManager,Admin")]
    public async Task<ActionResult<AgentChatResponse>> RunExcursionTriage(
        [FromBody] ExcursionTriageRequest req,
        CancellationToken ct)
    {
        var response = await _orchestrator.RunExcursionTriageWorkflowAsync(
            req.ZoneCode,
            req.RecordedTempCelsius,
            req.AllowedRange,
            ct);
        return Ok(response);
    }
}
