using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using PharmaWms.Agents;
using PharmaWms.Agents.Tools;
using PharmaWms.Agents.Workflows;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Application.Services;
using PharmaWms.Infrastructure.Persistence;
using PharmaWms.Infrastructure.Security;
using Xunit;

namespace PharmaWms.AgentHarness;

public sealed class AgentHarnessTests
{
    private static async Task<PharmaWmsDbContext> CreateSeededDbAsync()
    {
        var options = new DbContextOptionsBuilder<PharmaWmsDbContext>()
            .UseInMemoryDatabase($"Harness_{Guid.NewGuid():N}")
            .Options;

        var db = new PharmaWmsDbContext(options);
        await db.Database.EnsureCreatedAsync();
        await DbSeeder.SeedAsync(db, new BcryptPasswordHasher());
        return db;
    }

    [Fact]
    public void GxPGuardrail_AiToolsAreStrictlyReadOnlyOrProposalOnly()
    {
        using var db = new PharmaWmsDbContext(new DbContextOptionsBuilder<PharmaWmsDbContext>()
            .UseInMemoryDatabase($"Guardrail_{Guid.NewGuid():N}").Options);
        var tools = new WarehouseTools(db, new FefoAllocationService()).AsAITools();

        var toolNames = tools.Select(t => t.Name).ToList();
        toolNames.Should().NotBeEmpty();
        toolNames.Should().NotContain(n =>
            n.Contains("Release", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Approve", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Reject", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Delete", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task WarehouseTools_CanQueryExpiringBatchesAndProposeFefoPick()
    {
        await using var db = await CreateSeededDbAsync();
        var tools = new WarehouseTools(db, new FefoAllocationService());

        var expiring = await tools.GetExpiringBatchesAsync(withinDays: 30);
        expiring.Should().NotBeNull();

        var plan = await tools.ProposeFefoPickPlanAsync("API-PARA-001", 400m);
        plan.Should().NotBeNull();
    }

    [Fact]
    public async Task Orchestrator_CopilotAndExcursionWorkflow_EnforceGxPGuidance()
    {
        await using var db = await CreateSeededDbAsync();
        var tools = new WarehouseTools(db, new FefoAllocationService());
        var orchestrator = new PharmaAgentOrchestrator(new MockPharmaChatClient(), tools);

        var copilotReply = await orchestrator.AskCopilotAsync("Can you release LOT-MCC-2026-Q1?");
        copilotReply.AgentName.Should().Be("PharmaInventoryCopilot");
        copilotReply.Reply.Should().Contain("21 CFR Part 11");

        var triageReply = await orchestrator.RunExcursionTriageWorkflowAsync("Z-CLD", 11.4m, "2°C – 8°C");
        triageReply.AgentName.Should().Be("ExcursionTriageWorkflow");
        triageReply.Reply.Should().Contain("SOP-WH-012");
    }
}
