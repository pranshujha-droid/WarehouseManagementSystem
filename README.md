# PharmaWMS — GxP & AI-Enabled Warehouse Management Monorepo

An end-to-end **Pharmaceutical Warehouse Management System** built as a monorepo with **independent build and deployment pipelines** for Backend (.NET 8 + Microsoft Agent Framework + PostgreSQL/pgvector), MCP Server (.NET 8), and Frontend (React.js + TypeScript + Vite).

## Monorepo Structure
- `services/api/` — Clean Architecture **.NET 8** API (`Domain`, `Application`, `Infrastructure`, `Agents`, `Api`) + `Dockerfile`
- `services/mcp/` — Standalone **.NET 8 MCP Server** (`PharmaWms.McpServer`) + `Dockerfile`
- `apps/web/` — **React.js + TypeScript + Tailwind CSS** SPA + `Dockerfile`
- `tests/` — `UnitTests`, `IntegrationTests`, and `AgentHarness` (AI tool & GxP guardrail evals)
- `.github/workflows/` — Path-filtered independent CI/CD (`api-ci-cd.yml`, `mcp-ci-cd.yml`, `web-ci-cd.yml`)

## Quick Start (Docker Compose)
```bash
cp .env.example .env
docker compose up --build
```
- **Web UI:** http://localhost:3000
- **API & Swagger:** http://localhost:5000/swagger

## Seeded Plant Accounts (Password: `Pharma@2026!`)
| Username | Role |
| :--- | :--- |
| `qa.officer` | `QaOfficer` (21 CFR Part 11 E-Signature QA Disposition) |
| `qc.analyst` | `QcAnalyst` |
| `operator1` | `WarehouseOperator` (GRN Receiving & FEFO Picking) |
| `wh.manager` | `WarehouseManager` |
| `admin` | `Admin` |

## Run Tests Locally
```bash
dotnet test PharmaWms.sln
```
