# PharmaWMS Architecture

PharmaWMS is a GxP-compliant, AI-enabled Pharmaceutical Warehouse Management System built as a Clean Architecture .NET 8 monorepo with a React + TypeScript SPA and standalone MCP Server.

## Component Overview

```mermaid
flowchart LR
    Web["apps/web (React + Vite + SignalR)"] --> Api["PharmaWms.Api (Controllers, Hubs, Extensions)"]
    Api --> App["PharmaWms.Application (Services/*, DTOs)"]
    Api --> Infra["PharmaWms.Infrastructure (EF Core, Integrations/Sap, Extensions)"]
    Api --> Agents["PharmaWms.Agents (MAF Copilot & Tools)"]
    App --> Domain["PharmaWms.Domain (Entities, Enums, Attributes)"]
    Infra --> App
    Infra --> Db["PostgreSQL 16 + pgvector"]
    Infra --> Sap["SAP S/4HANA OData (Live / Mock)"]
    Mcp["PharmaWms.McpServer"] --> Infra
```

## Solution Structure
- `services/api/PharmaWms.Domain/` — Entities, enums, `BaseEntity`, and `[Service]` attribute.
- `services/api/PharmaWms.Application/` — Feature-grouped `Services/<Module>/` (`Scanning/`, `Putaway/`, `FefoAllocationService`), DTOs, and `IAppDbContext`.
- `services/api/PharmaWms.Infrastructure/` — EF Core `PharmaWmsDbContext`, `AuditSaveChangesInterceptor`, `Integrations/Sap/`, and `Extensions/` (`AddAnnotatedServices`).
- `services/api/PharmaWms.Agents/` — Microsoft Agent Framework orchestrator & warehouse tools.
- `services/api/PharmaWms.Api/` — Thin `[ApiController]` endpoints, SignalR `WarehouseHub`, `Extensions/`, and `Program.cs`.
- `services/mcp/PharmaWms.McpServer/` — Standalone .NET 8 MCP server.
- `apps/web/` — React 18 + TypeScript + Tailwind CSS + SignalR real-time UI.
- `tests/` — `UnitTests`, `IntegrationTests`, and `AgentHarness` organized under `TestCases/`.
