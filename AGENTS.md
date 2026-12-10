# AGENTS.md — Coding Standards & Conventions

These standards are mandatory for all human and AI contributors working in `PharmaWms`.

## 1. Service & Interface Organization
- **Colocated Feature Folders**: Group every domain service and its contract in `Services/<Module>/` (or `Integrations/<Module>/` for external systems):
  - `I<Feature>Service.cs` — interface contract
  - `<Feature>Service.cs` — sealed implementation
- **One Type Per File**: Never place multiple public classes or unrelated contracts in the same `.cs` file.

## 2. Dependency Injection & Loose Coupling
- **Interface-Only Injection**: Controllers and services must depend on interfaces (`IScanningService`, `ISmartPutawayService`, `ISapSyncService`), never concrete service classes or static utility helpers.
- **`[Service]` Auto-Discovery**: Decorate service implementations with `[Service]` (from `PharmaWms.Domain.Attributes`) so `AddAnnotatedServices(...)` in `Extensions/` registers all implemented interfaces automatically.
- **C# 12 Primary Constructors**: Prefer primary constructors for dependency injection:
  ```csharp
  [Service]
  public sealed class ScanningService(
      IAppDbContext db,
      IBarcodeRfidParser parser,
      IEnumerable<IScanTargetResolver> resolvers,
      IInventoryRealtimeNotifier notifier) : IScanningService
  ```

## 3. Domain Modeling & Enums
- **Enums Over Magic Strings/Numbers**: Use strongly-typed C# enums (`ScanType`, `ScanEntityType`, `BatchStatus`, `SapDocumentType`, `ReturnStatus`) in backend entities/DTOs and matching TypeScript `enum`s in `apps/web/src/types/`.
- **Encapsulated Domain Behavior**: Put state transitions and invariants on domain entities (e.g., `StorageBin.HasCapacityFor`, `StorageBin.AllocateLoad`, `Shipment.MarkDispatched`).

## 4. Testing Layout
- Group tests by domain under `TestCases/<Module>/` in `PharmaWms.UnitTests` and `PharmaWms.IntegrationTests`.
- Always run `dotnet build PharmaWms.sln`, `dotnet test PharmaWms.sln`, and `npm run build` (in `apps/web`) before finalizing changes.
