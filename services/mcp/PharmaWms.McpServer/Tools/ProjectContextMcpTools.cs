using System.ComponentModel;
using ModelContextProtocol.Server;

namespace PharmaWms.McpServer.Tools;

[McpServerToolType]
public sealed class ProjectContextMcpTools
{
    private static string FindRepoRoot()
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var dir = new DirectoryInfo(start);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "PharmaWms.sln")))
                    return dir.FullName;
                dir = dir.Parent;
            }
        }
        return Directory.GetCurrentDirectory();
    }

    [McpServerTool(Name = "get_project_overview")]
    [Description("Get a complete architectural and tech-stack overview of the PharmaWMS repository.")]
    public object GetProjectOverview()
    {
        var root = FindRepoRoot();
        return new
        {
            ProjectName = "PharmaWMS",
            Description = "GxP & 21 CFR Part 11 compliant Pharmaceutical & Vaccine Warehouse Management System",
            RepoRoot = root,
            TechStack = new
            {
                Backend = ".NET 8 (ASP.NET Core Web API, SignalR, EF Core 8, Npgsql + pgvector, Serilog, Swashbuckle)",
                Database = "PostgreSQL 16 + pgvector (Neon Cloud: Postgres + Auth + AI Gateway + Realtime)",
                Frontend = "React 18 + TypeScript + Vite + Tailwind CSS + TanStack Query + @microsoft/signalr",
                AiAndMcp = "Microsoft Agent Framework + ModelContextProtocol stdio server (PharmaWms.McpServer)",
                Testing = "xUnit + FluentAssertions + WebApplicationFactory (App.Tests)"
            },
            FolderStructure = new
            {
                App = "Single consolidated backend project (Controllers/, Services/<Module>/, Integrations/, Models/, Database/, Attributes/, Extensions/, Security/, Hubs/, Filters/, Agents/)",
                AppTests = "Consolidated test project (Fixtures/, TestCases/<Domain>/)",
                Web = "apps/web/ (React SPA: src/pages/, src/components/, src/auth/, src/hooks/, src/types/, src/api/)",
                Mcp = "services/mcp/PharmaWms.McpServer/ (Stdio MCP server exposing warehouse + project-context tools)"
            }
        };
    }

    [McpServerTool(Name = "get_coding_patterns_and_standards")]
    [Description("Return mandatory coding standards, DI patterns, folder conventions, and architecture docs (AGENTS.md & ARCHITECTURE.md).")]
    public async Task<object> GetCodingPatternsAndStandardsAsync(CancellationToken ct = default)
    {
        var root = FindRepoRoot();
        var agentsPath = Path.Combine(root, "AGENTS.md");
        var archPath = Path.Combine(root, "ARCHITECTURE.md");

        var agentsMd = File.Exists(agentsPath) ? await File.ReadAllTextAsync(agentsPath, ct) : string.Empty;
        var archMd = File.Exists(archPath) ? await File.ReadAllTextAsync(archPath, ct) : string.Empty;

        return new
        {
            MandatoryPatterns = new[]
            {
                "Colocated feature folders: Services/<Module>/I<Feature>Service.cs + <Feature>Service.cs",
                "One public type per .cs file",
                "Interface-only injection in Controllers and Services (no concrete service injection or static helpers)",
                "[Service] attribute on implementations for AddAnnotatedServices(...) auto-discovery",
                "C# 12 primary constructors for dependency injection",
                "Strongly-typed C# enums in App/Models/Enums/PharmaEnums.cs and matching TS enums in apps/web/src/types/wms.ts",
                "Encapsulated domain behavior on entities (e.g., StorageBin.HasCapacityFor, BatchLot.RecordTorExposure, Shipment.MarkDispatched)"
            },
            AgentsMd = agentsMd,
            ArchitectureMd = archMd
        };
    }

    [McpServerTool(Name = "get_implemented_features")]
    [Description("List every implemented feature module, its API endpoints, services, database entities, and frontend pages.")]
    public object GetImplementedFeatures()
    {
        return new
        {
            Modules = new object[]
            {
                new
                {
                    Module = "Auth & 21 CFR Part 11 Security",
                    Backend = new[] { "AuthController (/api/auth/login, /signup, /refresh, /logout, /update-password, /register, /me)", "Services/Auth/IAuthService.cs & AuthService.cs" },
                    Frontend = new[] { "LoginPage.tsx (Sign In + Sign Up)", "ChangePasswordModal.tsx", "AuthContext.tsx", "ProtectedRoute role guards" },
                    Notes = "BCrypt passwords, JWT + rotating RefreshTokens, E-Signature verification, immutable AuditLogs."
                },
                new
                {
                    Module = "Real-Time Inventory Tracking",
                    Backend = new[] { "InventoryController (/api/inventory/live, /bins, /movements)", "WarehouseHub (/hubs/warehouse)", "Services/Realtime/InventoryRealtimeNotifier.cs" },
                    Frontend = new[] { "LiveInventoryPage.tsx", "hooks/useWarehouseRealtime.ts (@microsoft/signalr)" }
                },
                new
                {
                    Module = "Barcode / RFID Scanning & Smart Put-Away",
                    Backend = new[] { "ScanningController (/api/scanning/scan, /rfid-bulk, /history)", "PutawayController (/api/putaway/pending, /recommend/{id}, /execute, /transfer)", "Services/Scanning/ (Strategy resolvers + GS1-128 parser)", "Services/Putaway/ (Strategy scoring rules)" },
                    Frontend = new[] { "ScannerPutawayPage.tsx" }
                },
                new
                {
                    Module = "FEFO Picking, Receiving (GRN) & Cold Chain",
                    Backend = new[] { "ReceivingController", "PickingController (directed bin-ordered pick path)", "ColdChainController", "BatchesController (QA disposition + E-Signature)" },
                    Frontend = new[] { "ReceivingPage.tsx", "PickingPage.tsx", "ColdChainPage.tsx", "BatchesPage.tsx" }
                },
                new
                {
                    Module = "Shipping & Returns (RMA)",
                    Backend = new[] { "ShippingReturnsController (/api/shipping-returns/shipments, /dispatch, /returns, /disposition)" },
                    Frontend = new[] { "ShippingReturnsPage.tsx" }
                },
                new
                {
                    Module = "SAP S/4HANA ERP Integration",
                    Backend = new[] { "SapIntegrationController (/api/sap/status, /logs, /logs/{id}/retry, /sync-grn/{id})", "Integrations/Sap/ (ISapErpClient, SapErpClient, ISapSyncService, SapSyncService)" },
                    Frontend = new[] { "SapIntegrationPage.tsx" }
                },
                new
                {
                    Module = "5-Mode Warehouse Operations Hub",
                    Backend = new[] { "WarehouseOperationsController (/api/operations/*)", "Services/Operations/IWarehouseOperationsService.cs & WarehouseOperationsService.cs" },
                    Frontend = new[] { "OperationsHubPage.tsx (01 Central DCs, 02 Factory & Batch Trace, 03 Distributor UOM & Beats, 04 3PL Multi-Client & Billing, 05 Multi-Channel Pools & Return Grading)" }
                },
                new
                {
                    Module = "Pharma & Vaccine GxP Compliance",
                    Backend = new[] { "PharmaComplianceController (/api/pharma-compliance/*)", "Services/Compliance/IPharmaComplianceService.cs & PharmaComplianceService.cs", "ExpiryMonitorBackgroundService.cs" },
                    Frontend = new[] { "PharmaCompliancePage.tsx (DSCSA Serialization, Vaccine TOR & VVM, 1-Click Recall, Narcotics Dual-Custody, Vaccine Kits & Expiry Sweep, Deviation & CAPA)" }
                },
                new
                {
                    Module = "Neon Cloud Services",
                    Backend = new[] { "NeonController (/api/neon/status, /realtime/seal)", "Integrations/Neon/NeonIntegrationService.cs", "Database/NeonConnectionHelper.cs" },
                    Services = new[] { "Neon Postgres (DATABASE_URL_POOLED / DATABASE_URL)", "Neon Auth (NEON_AUTH_BASE_URL)", "Neon AI Gateway (NEON_AI_GATEWAY_BASE_URL)", "Neon Realtime (NEON_REALTIME_URL)" }
                }
            }
        };
    }

    [McpServerTool(Name = "list_project_files")]
    [Description("List source files in App/, apps/web/src/, App.Tests/, and services/mcp/ so any AI can discover the exact codebase layout.")]
    public object ListProjectFiles(
        [Description("Optional subfolder filter (e.g. 'App/Services', 'App/Controllers', 'apps/web/src')")] string? folder = null)
    {
        var root = FindRepoRoot();
        var targets = string.IsNullOrWhiteSpace(folder)
            ? new[] { "App", "apps/web/src", "App.Tests", "services/mcp/PharmaWms.McpServer" }
            : new[] { folder.Trim() };

        var files = new List<string>();
        foreach (var t in targets)
        {
            var full = Path.GetFullPath(Path.Combine(root, t));
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !Directory.Exists(full))
                continue;

            foreach (var f in Directory.EnumerateFiles(full, "*.*", SearchOption.AllDirectories))
            {
                if (f.Contains("\\bin\\", StringComparison.OrdinalIgnoreCase) ||
                    f.Contains("\\obj\\", StringComparison.OrdinalIgnoreCase) ||
                    f.Contains("\\node_modules\\", StringComparison.OrdinalIgnoreCase))
                    continue;

                files.Add(Path.GetRelativePath(root, f).Replace('\\', '/'));
            }
        }

        return new { RepoRoot = root, FileCount = files.Count, Files = files.OrderBy(x => x).ToList() };
    }

    [McpServerTool(Name = "read_project_file")]
    [Description("Read the contents of a source or documentation file in the PharmaWMS repository (max 400 lines per call).")]
    public async Task<object> ReadProjectFileAsync(
        [Description("Relative path from repo root (e.g. 'AGENTS.md' or 'App/Program.cs')")] string relativePath,
        [Description("1-based start line (default 1)")] int startLine = 1,
        [Description("Max lines to read (default 250, max 400)")] int maxLines = 250,
        CancellationToken ct = default)
    {
        var root = FindRepoRoot();
        var rootWithSep = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var fullPath = Path.GetFullPath(Path.Combine(root, relativePath.Trim()));
        if (!fullPath.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("Access outside repository root is not allowed.");

        var normalizedRel = Path.GetRelativePath(root, fullPath).Replace('\\', '/');
        var fileName = Path.GetFileName(fullPath);
        if (fileName.StartsWith(".env", StringComparison.OrdinalIgnoreCase) ||
            fileName.Equals("credentials.json", StringComparison.OrdinalIgnoreCase) ||
            normalizedRel.StartsWith(".git/", StringComparison.OrdinalIgnoreCase) ||
            normalizedRel.Contains("/bin/", StringComparison.OrdinalIgnoreCase) ||
            normalizedRel.Contains("/obj/", StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException($"Access to '{normalizedRel}' is denied.");
        }

        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"File not found: {relativePath}");

        var allLines = await File.ReadAllLinesAsync(fullPath, ct);
        var startIdx = Math.Max(0, startLine - 1);
        var count = Math.Clamp(maxLines, 1, 400);
        var slice = allLines.Skip(startIdx).Take(count).ToArray();

        return new
        {
            Path = Path.GetRelativePath(root, fullPath).Replace('\\', '/'),
            TotalLines = allLines.Length,
            StartLine = startIdx + 1,
            EndLine = startIdx + slice.Length,
            Content = string.Join('\n', slice)
        };
    }
}
