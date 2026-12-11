# PharmaWMS: Verified Review and Implementation Plan

Written for: the engineer and QA lead at Panacea Biotec who will implement these fixes and features.

Scope: the full repository as of the uncommitted working tree on `main` (commit `f0cb5d5`). Reviewed by read-only code inspection across five areas, plus a build and test run.

---

## 1. Summary

PharmaWMS has a strong foundation: BCrypt hashing, rotating refresh tokens, e-signature capture on QA disposition, immutable-intent audit logging, FEFO allocation logic, and a broad feature set (receiving, picking, shipping/RMA, cold chain, SAP integration, operations hub, GxP compliance module).

The review found **the system is not yet safe to use for GxP-regulated release, recall, or dispatch decisions.** The most serious gaps are:

1. A recalled or on-hold batch can still be **dispatched**.
2. The **audit trail can be edited or deleted** through the application.
3. **Concurrent picks can double-allocate stock**, and quantities can go negative.
4. **Returns can be restocked without e-signature or QA checks.**
5. **Cold-chain excursions are recorded but nothing acts on them.**
6. **SAP posts can be duplicated or faked**, and document numbers are generated locally.
7. **Security defaults are unsafe**: committed signing key and DB credentials, seeded shared passwords, anonymous self-signup, and an MCP tool that can read `.env`.
8. **Barcode parsing does not handle real GS1-128 scanner output.**

Build status: `dotnet build PharmaWms.sln` succeeds with 0 warnings. `npm run build` and `tsc --noEmit` in `apps/web` succeed. `dotnet test` runs 17 tests: 16 pass, 1 fails (see item T1).

---

## 2. How findings were verified

| Label | Meaning |
|---|---|
| **Confirmed** | I read the code or ran a search that directly shows the issue. |
| **Reported** | A read-only review pass found it by reading code. Its file and line references are specific, but I have not re-read each one. Re-check before fixing. |
| **Unverified** | The review could not confirm it. Needs a runtime test or a decision. |

Only one item was spot-checked by me: C1 (dispatch does not check batch status). The rest are Reported unless marked otherwise. Treat line numbers as starting points; they may have drifted.

---

## 3. Build and test status

| Check | Result |
|---|---|
| `dotnet build PharmaWms.sln` | Succeeded, 0 warnings, 0 errors |
| `dotnet test PharmaWms.sln` | 16 passed, 1 failed, 17 total |
| `npm run build` (apps/web) | Succeeded (1682 modules) |
| `npx tsc --noEmit` (apps/web) | 0 errors |

**T1 (Failing test).** `AuthAndGxPWorkflowTests.OperatorCannotPerformQaDisposition_Returns403` (`App.Tests/TestCases/AuthAndGxP/AuthAndGxPWorkflowTests.cs:42`) fails with "Expected batches not to be empty." The test asserts on seeded data. The likely cause is that the seeder does not create a batch the test expects, or the seed runs after the test reads. Fix the seed or the fixture so the test is deterministic. Do not weaken the 403 assertion.

Note: no compliance-module tests exist. The only related test is `WarehouseFeaturesTests.cs:51`, which covers `BatchLot.RecordTorExposure`.

---

## 4. Critical findings (fix before any pilot use)

### C1. Recalled, on-hold, or rejected batches can still be dispatched  *(Confirmed, plus Reported)*
- **Where:** `App/Controllers/ShippingReturnsController.cs:136-152` (`DispatchShipment`), `:139` calls `shipment.MarkDispatched(req.TrackingNumber)`. Also `App/Models/Entities/WarehouseEntities.cs:274-281`.
- **Confirmed:** a grep of `ShippingReturnsController.cs` shows no batch-status check on the dispatch path. The only status references are in return handling.
- **Problem:** dispatch never checks `BatchLot.Status`, `IsLocked`, or whether a `BatchRecall` exists for the lot. A batch put on hold or recalled after packing still ships. `Shipment.MarkDispatched` has no guard.
- **Fix:** Put the invariant in the entity. `Shipment.MarkDispatched` should require: shipment status is Packing, and every line's batch is Approved, not locked, and not under an active recall. Reject with a `DomainException` and an audit entry. Add a controller-level test for a recalled batch.
- **Acceptance:** dispatching a shipment with a recalled lot returns 409 and writes an audit row.

### C2. Audit trail is not immutable (21 CFR Part 11.10(e))  *(Confirmed, plus Reported)*
- **Where:** `App/Database/IAppDbContext.cs:23` exposes `DbSet<AuditLog> AuditLogs`. `App/Models/Entities/WarehouseEntities.cs:226-228` says "Append-only" but nothing enforces it. `App/Database/AuditSaveChangesInterceptor.cs:59` excludes `AuditLog` from auditing, so edits to audit rows are not themselves audited.
- **Confirmed:** `AuditLogs` is a writable `DbSet`, and no trigger, REVOKE, or EF guard appears in `PharmaWmsDbContext.cs` (only indexes are configured).
- **Fix (layered):**
  1. Postgres trigger on `"AuditLogs"` that raises on `UPDATE` and `DELETE`.
  2. Database role for the app with `INSERT, SELECT` only on `AuditLogs`.
  3. `SaveChanges` guard that throws if any `AuditLog` entry is `Modified` or `Deleted`.
  4. Optional: hash chain (each row stores the hash of the previous row) so tampering is detectable.
- **Acceptance:** a test attempts to modify and delete an audit row through the context and expects an exception; a SQL test attempts the same with the app role and expects a permission error.

### C3. Concurrent FEFO allocations can double-issue stock; quantities can go negative  *(Reported)*
- **Where:** `App/Controllers/PickingController.cs:155-166`. Reads `AvailableQuantity`, then `batch.AvailableQuantity -= alloc.AllocatedQuantity`.
- **Problem:** no row lock or concurrency token on `BatchLot`. Two concurrent picks can both see the same available quantity.
- **Fix:** add a `xmin` or `rowversion`-style concurrency token on `BatchLot`, retry on `DbUpdateConcurrencyException`, or use a conditional update `WHERE AvailableQuantity >= @qty`. Better: move the mutation into `BatchLot.Allocate(qty)` with a guard.
- **Acceptance:** a parallel test with two picks for the last unit results in exactly one success.

### C4. Returns can be restocked without e-signature, QA checks, or a movement record  *(Reported)*
- **Where:** `App/Controllers/ShippingReturnsController.cs:345-367`. Disposition `Restocked` sets `batch.Status = Approved`.
- **Problem:** no e-signature or password check (unlike `BatchesController.cs:142-152`), no check on return condition or recall/excursion reason, no movement row. `ShippingReturnsPage.tsx:125` sends only `'QA dispositioned via UI'` as the reason.
- **Fix:** require `ESignatureVerificationDto`. Block `Restocked` for `Recall` and `TemperatureExcursion` returns. Record a movement. Move the transition onto the entity.

### C5. QA disposition has no transition matrix; expiry is not checked on release  *(Reported)*
- **Where:** `App/Controllers/BatchesController.cs:157-163` and `:194`.
- **Problem:** Rejected, Exhausted, or Expired batches can be released to Approved. `ExpiryDateUtc` is never checked.
- **Fix:** define allowed transitions on `BatchLot` (e.g., Quarantine -> QcTesting -> Approved/Rejected; Approved -> OnHold -> Approved; any -> Expired when expiry passes). Reject everything else with 409. Block Approved when `ExpiryDateUtc <= UtcNow`.

### C6. Cold-chain excursions are recorded but nothing acts on them  *(Reported)*
- **Where:** `App/Controllers/ColdChainController.cs:238-268`. `ExcursionAlert.Status` is a free string (`WarehouseEntities.cs:209`).
- **Problem:** no acknowledge or resolve endpoint. No batch is held. Dispatch, pick, and putaway are not blocked. `ExcursionAlert` is referenced only in `ColdChainController` and `WarehouseTools`.
- **Fix:** make `Status` an enum. Add a resolve endpoint with e-signature. Auto-hold affected Approved batches on Critical excursions. Block dispatch and pick for held zones.

### C7. Pick completion is not concurrency-safe and can issue OnHold or Rejected stock  *(Reported)*
- **Where:** `App/Controllers/PickingController.cs:192-217`. Lines 198-199 `continue` silently when a batch is missing.
- **Fix:** run in a transaction with a row lock. Re-check batch status. Throw on a missing batch instead of skipping.

### C8. Barcode parser does not handle real GS1-128 scanner output  *(Reported)*
- **Where:** `App/Services/Scanning/Gs1BarcodeRfidParser.cs:10-14`. Regexes require literal parentheses such as `\(01\)`.
- **Problem:** scanners emit unparenthesized AI strings with FNC1 separators (ASCII 29). GTIN and batch extraction fail silently and fall back to the raw string. AI 17 (expiry) and AI 21 (serial) are not parsed. The batch regex `[A-Za-z0-9\-_]+` would swallow following AIs without FNC1 handling.
- **Fix:** parse both forms with a proper AI length table (variable-length AIs terminate with FNC1). Validate the GTIN check digit. Normalize GTIN-8/12/13 to 14 digits. Return a parse error, not a silent fallback.
- **Acceptance:** golden tests from real scanner samples for AI 01+17+10 and 01+21 with and without FNC1.

---

## 5. High findings

### Dispatch, recall, and reservations

**H1. Recall does not release reservations.**  *(Reported)*
`App/Services/Compliance/PharmaComplianceService.cs:151-158` cancels pick orders but does not subtract their allocations from `batch.ReservedQuantity`.
**Fix:** on recall, release each line's allocation back to Available, or to Quarantine if the batch is recalled.

**H2. Recall is not e-signed.**  *(Reported)*
`PharmaComplianceService.cs:139-208` and `PharmaComplianceController.cs:43`. The audit row uses `AuditAction.Update`. `BatchRecall` has no e-signature foreign key (`WarehouseEntities.cs:426-438`).
**Fix:** require password re-verification, as `CloseCapaAsync` does, and store an `ESignatureRecordId` on `BatchRecall`.

**H3. Already-shipped stock is only a JSON snapshot.**  *(Reported)*
`PharmaComplianceService.cs:160-165, 206`. No shipment is flagged, no customer-notification task exists, and the snapshot includes cancelled shipments.
**Fix:** add a recall-notification status per affected shipment. Exclude cancelled shipments. Create a notification task per customer.

**H4. Recall of an already-recalled batch is accepted.**  *(Reported)*
`PharmaComplianceService.cs:37` and the recall path. Duplicate recalls are not blocked.
**Fix:** reject a second active recall for the same lot.

### Electronic signatures

**H5. E-signature records in the compliance module are incomplete.**  *(Reported)*
`PharmaComplianceService.cs:246-254` sets only UserId, EntityName, EntityId, Meaning, and Reason. `SignerUsername`, `SignerFullName`, `SignerRole`, and `ActionName` are blank. `BatchesController.cs:165-175` sets all of them.
**Fix:** extract one shared e-signature builder used by every signing path.

**H6. Narcotics dual custody does not move stock and the primary signer is not re-authenticated.**  *(Reported)*
`PharmaComplianceService.cs:232-270` writes a log row only. It does not:
- check that the batch is a controlled substance,
- validate quantity (negatives are accepted),
- reconcile against stock.

The primary operator is identified only by JWT, with no password re-entry (21 CFR 11.200 expects two identification components per signing). The witness role is unrestricted (any active user). Failed witness attempts are not audit-logged, and there is no lockout.
**Fix:** require password for both signers. Restrict the witness role to QA or a supervisor role. Validate the controlled-substance flag and quantity. Move stock as part of the transaction. Audit failed witness attempts.

**H7. Hard-coded default witness password in the UI.**  *(Reported)*
`apps/web/src/pages/PharmaCompliancePage.tsx:33` pre-fills a password string in the witness field.
**Fix:** remove the default. Never ship a password-like default value. Rotate the password if it was used anywhere real.

### CAPA and deviations

**H8. CAPA can be closed again, and has no state machine or close UI.**  *(Reported)*
`PharmaComplianceService.cs:417-436`, `:436`. `req.RootCause.Trim()` throws NullReferenceException on null. No frontend button calls the close endpoint (`PharmaCompliancePage.tsx` has none).
**Fix:** enforce `Open -> Investigating -> ActionPlan -> Closed`. Reject re-close. Validate required fields. Add a close button with e-signature to the UI.

### Vaccine, TOR, and expiry

**H9. TOR auto-hold only fires for Approved batches.**  *(Reported)*
`App/Models/Entities/WarehouseEntities.cs:143`. A Quarantine batch that breaches is not held, yet `PharmaComplianceService.cs:123` says it was placed OnHold.
**Fix:** hold on breach regardless of prior status, or change the message to match actual behavior.

**H10. No per-event TOR history; MaxTorMinutes is global.**  *(Reported)*
`WarehouseEntities.cs:126-131`. Only an accumulated total and a text reason are kept. Individual exposure events cannot be reconstructed. The default is a global 720 minutes, not product-specific.
**Fix:** add a `TorExposureEvent` table (timestamp, duration, temperature, source). Make the limit a per-product attribute.

**H11. Kitting ignores expiry; expiry sweep skips OnHold and Rejected stock.**  *(Reported)*
- Kitting (`PharmaComplianceService.cs:299-304`) checks only status, not `ExpiryDateUtc` or `RetestDue`. Vaccine and diluent batches may be the same lot.
- Expiry sweep (`:348-351`) ignores OnHold, QcTesting, and Rejected batches, so expired stock on hold never reaches Expired. Reservations and bin load on expired batches are not released.
**Fix:** check expiry on both batches. Reject same-lot kits. Sweep all non-terminal statuses. Release reservations and bin load on expiry.

**H12. Expiry monitor background service has no distributed lock.**  *(Reported)*
`App/Services/Compliance/ExpiryMonitorBackgroundService.cs:3` uses namespace `PharmaWms.Api.Services` while the file lives under `Services/Compliance/`. Multiple app instances can race. The sweep writes no explicit audit row.
**Fix:** use a Postgres advisory lock. Fix the namespace. Write an explicit audit entry per sweep run and per batch changed.

**H13. Serialization hierarchy issues.**  *(Reported)*
- `PharmaComplianceService.cs:36-54`: an existing child can be silently re-parented to a new parent with no audit reason.
- `:91-93`: decommission cascades to all children unconditionally and accepts any target status. Units can be set back to Active or Shipped.
- `:57`: `ChildCount = req.ChildSgtins.Count` reports the raw request count, including duplicates and blanks.
**Fix:** reject re-parenting unless an explicit disaggregate action is used. Restrict status transitions in `SerializedUnit`. Stop cascade at Shipped. Count only the aggregated children.

**H14. Stock quantities change without movement records.**  *(Reported)*
- `PickingController.cs:165-166` (allocation)
- `ShippingReturnsController.cs:103-104` (reservation)
- `ShippingReturnsController.cs:362-364` (restock bin move)
- `BatchScanResolver.cs:54-71` (cycle count, which ignores `ReservedQuantity`, needs no reason or e-signature, and can apply to quarantined or rejected batches)
**Fix:** every quantity change creates a `StockMovement` row inside the same transaction.

**H15. Cycle count and scan write paths lack role restrictions.**  *(Reported)*
`ScanningController.cs:215-239`. `Scan` and `rfid-bulk` have only class-level `[Authorize]`. Any authenticated user, including QcAnalyst, can trigger putaway or cycle-count changes.
**Fix:** restrict mutating scan actions to operator and supervisor roles.

**H16. Cycle count can set negative quantities.**  *(Reported)*
`BatchScanResolver.cs:56-57`. Sets `AvailableQuantity` to any value.
**Fix:** validate non-negative and require a reason with e-signature above a threshold.

### Receiving

**H17. Receipt has no duplicate guard, and the page has no in-flight guard.**  *(Reported)*
`ReceivingController.cs:61-153` and `ReceivingPage.tsx:51-69`. Double submit creates duplicate GRNs and batches. Expiry and manufactured dates are not validated (default `DateTime` or expiry before manufacture is accepted). `SpecifyKind` relabels client times without converting them.
**Fix:** unique constraint on (PO, supplier lot). Disable the submit button while the request is in flight. Validate `expiry > manufactured` and reject default dates. Convert times to UTC.

**H18. Receipt never allocates bin load.**  *(Reported)*
`ReceivingController.cs:133-134` never calls `StorageBin.AllocateLoad`. Quarantine bin load is understated. `CreateReturn` does update load (`ShippingReturnsController.cs:297`), so the two paths disagree.
**Fix:** call `AllocateLoad` on receipt.

**H19. Receiving page fabricates regulatory data.**  *(Reported)*
- `ReceivingPage.tsx:48-63`: hard-coded expiry (now + 365 days), manufactured date set to now, and `coaDocumentUrl: 'COA-UPLOADED'`. These are saved as real lot data.
- `ColdChainPage.tsx:44-49`: writes sensor `'SENS-CLD-01'` and humidity `55` into the regulatory temperature log.
- `ScannerPutawayPage.tsx:93`: attributes RFID reads to `'RFID-GATE-01'` and `'Z-AMB'`.
- `ShippingReturnsPage.tsx:45-49`: prefills party and reason.
**Fix:** remove every fabricated default. Require the user to enter real values. Fabricated regulatory records are a serious GxP problem; these must be removed before pilot use.

**H20. Returned lots get invented dates and lose their original lot link.**  *(Reported)*
`ShippingReturnsController.cs:277-293`: `ManufacturedDateUtc = UtcNow.AddMonths(-3)`, `ExpiryDateUtc = UtcNow.AddDays(ShelfLifeDays)`. `ReturnOrderLineRequest.BatchLotId` (`WarehouseDtos.cs:248`) is ignored, so returns cannot be traced to the original lot for recall.
**Fix:** link returns to the original `BatchLotId` and inherit its dates.

### Putaway and disposition

**H21. Putaway ignores requested quantity.**  *(Reported)*
`PutawayController.cs:397`: `BinTransferRequest.Quantity` is never used; the whole batch moves.
**Fix:** support partial transfers or reject a quantity that doesn't match.

**H22. Storage-condition check applies only to Approved stock.**  *(Reported)*
`SmartPutawayService.cs:94-101`. Quarantine, QcTesting, OnHold, and Rejected stock can go into approved or cold bins. Line 88 falls back to `InitialQuantity` when `AvailableQuantity` is 0, inflating bin load, and `ReleaseLoad` later uses a different quantity, so bin load drifts.
**Fix:** apply storage checks to all statuses. Use one quantity source for allocate and release.

**H23. QA release sets the storage bin directly.**  *(Reported)*
`BatchesController.cs:180-192` bypasses `IsLocked`, capacity, storage-condition checks, and `AllocateLoad`/`ReleaseLoad`. A cold-chain material can be released into an ambient bin.
**Fix:** route through the same putaway validation.

### Shipping and returns

**H24. Negative quantities pass validation.**  *(Reported)*
`ShippingReturnsController.cs:100-104` has no `Quantity > 0` check. A negative value passes `AvailableQuantity < qty` and increases stock. The same gap exists at `:286-287` (returns) and `BatchScanResolver.cs:56-57`.
**Fix:** validate positive quantities at the DTO and entity level.

**H25. Batch status in shipments and returns.** *(Reported)* Covered by C1 and C4.

### Security and platform

**H26. Default signing key and DB credentials are committed.**  *(Reported)*
`App/appsettings.json:3` (DB credential) and `:8` (signing key marked DEV_ONLY); `App/appsettings.Development.json:3`; `App/Security/JwtSettings.cs:8` (default key); `App/Extensions/InfrastructureServiceCollectionExtensions.cs:40` (fallback connection string). The strong-key check runs only in Production (`Program.cs:51-55`). Any staging or UAT environment that inherits base config can mint tokens for any role, including Admin.
**Fix:** fail startup in every non-Development environment if the key is missing, short, or contains `DEV_ONLY`. Remove the fallback connection string. Rotate any credential that was ever committed.

**H27. Seeded shared passwords for five accounts, including `admin`.**  *(Reported)*
`App/Database/DbSeeder.cs:21, 30, 39, 48, 57`. Seeding runs in Development, or when `SEED_DEMO_DATA=true`, and only when the users table is empty. `Program.cs:21` loads `.env` before the seed check, and `InfrastructureServiceCollectionExtensions.cs:34-36` prefers `DATABASE_URL`. A Development run can therefore seed a real Neon database.
**Fix:** generate a random bootstrap password, or require an explicit setup step. Never seed in a non-dev environment. Change every seeded password.

**H28. Anonymous self-signup creates active accounts with tokens.**  *(Reported)*
`App/Controllers/AuthController.cs:21-24` is `[AllowAnonymous]`. `AuthService.cs:70-117` creates an active user and returns tokens immediately. The role is forced to WarehouseOperator (line 87), which is good, but there is no approval step.
**Fix:** disable self-signup in GxP deployments, or create accounts inactive until an Admin approves.

**H29. Refresh tokens stored in plaintext.**  *(Reported)*
`App/Models/Entities/AuthEntities.cs:25` holds the raw token with a unique index (`PharmaWmsDbContext.cs:69`). A database read grants 7-day session takeover.
**Fix:** store a SHA-256 hash of the token and compare hashes.

**H30. No account lockout and no login rate limiting.**  *(Reported)*
`App/Services/Auth/AuthService.cs:24-38` writes a LoginFailed audit row but has no failure counter or delay. `AuthEntities.cs:6-19` has no `AccessFailedCount` or `LockoutEnd`. Password-only re-auth is also unthrottled at `BatchesController.cs:151`, `PharmaComplianceService.cs:240` and `:423`.
**Fix:** add lockout fields, a lockout check before password verify, and ASP.NET rate-limiter policies on login and e-signature endpoints.

**H31. MCP `read_project_file` can read `.env`.**  *(Reported)*
`services/mcp/PharmaWms.McpServer/Tools/ProjectContextMcpTools.cs:186-197` reads any file under the repo root with no denylist. `.env` contains the Neon database URL, AI gateway token, and realtime secret. Any MCP client can read them.
**Fix:** deny `.env*`, `.git`, `bin`, and `obj` paths. Also fix the prefix check in `:188` (see M9).

**H32. SAP posts can be faked and duplicated.**  *(Reported; not independently checked)*
- Blank `BaseUrl` in Production (`appsettings.Production.json`, `UseMock: false`) falls back to mock mode (`SapErpClient.cs:61`), which logs "POSTED" and "Synced". This is Critical if confirmed.
- The document number is generated locally (`SapErpClient.cs:105`, `SAP-{timestamp}`), not read from SAP's response.
- No idempotency. `SapIntegrationController.cs:101-131` (`SyncGrn`) and `SapSyncService.cs:32-46` always insert a log and always post. Repeated calls create duplicate goods receipts.
- `RetryLog` (`SapIntegrationController.cs:76-82`) does not check status, so Synced logs can be re-posted. It passes the stored JSON string as the payload, so SAP receives a quoted string.
- `PharmaWmsDbContext.cs:223-228` has no unique index on (DocumentType, LocalReference).
- S/4HANA OData writes often require an X-CSRF-Token fetch first. Not checked.
**Fix:** fail startup when `UseMock` is false and `BaseUrl` is empty. Parse the real document number from SAP's response. Add a filtered unique index on (DocumentType, LocalReference) where Status = Synced. Return the existing Synced log instead of re-posting. Retry only Failed logs. Deserialize the stored JSON before posting. Confirm the CSRF flow against a sandbox.

---

## 6. Medium findings

| ID | Finding | Where | Fix |
|---|---|---|---|
| M1 | Frontend sends hard-coded `materialId` fallback and zone codes | `OperationsHubPage.tsx:101-103` | Load from API; fail visibly if none |
| M2 | Charges are not idempotent; each click creates a billable charge | `WarehouseOperationsService.cs:274-296`, `OperationsHubPage.tsx:118-124` | Unique (ClientTenantId, ActivityType, ReferenceNumber); stable reference from the user action |
| M3 | Client code uniqueness not checked (index unverified) | `WarehouseOperationsService.cs:258-272` | Check and add unique index |
| M4 | Channel reservations are ignored at allocation; no reservation is persisted | `WarehouseOperationsService.cs:21-69` | Subtract active reservations; persist on commit |
| M5 | Return grading has no state check and no e-signature for final grade | `WarehouseOperationsService.cs:332-343` | State check; QA e-signature for final grade |
| M6 | Replenishment completion can overwrite completion time | `WarehouseOperationsService.cs:223-264` | Status guard |
| M7 | Waves are status flips with no link to pick orders | Operations Hub mode 01 | Link waves to pick orders |
| M8 | Realtime does not refresh most pages; alert and disposition events have no listeners | `useWarehouseRealtime.ts:30-40`, `ColdChainController.cs:274`, `BatchesController.cs:226` | Subscribe to all events; invalidate batches, excursion-alerts, pick-orders, and dashboard queries |
| M9 | Path prefix check lacks a separator (sibling folder bypass) | `ProjectContextMcpTools.cs:188` | Compare against `root + Path.DirectorySeparatorChar` |
| M10 | SAP status always reports connected | `SapErpClient.cs:42-46` | Real health probe |
| M11 | Refresh-token reuse does not revoke the token family | `AuthService.cs:125-126` | Revoke all user tokens on reuse |
| M12 | Logout does not invalidate the access token (60 min default, 30 in Production) | `AuthService.cs:150-179`, `JwtTokenService.cs:25` | Shorter access lifetime; token-version claim |
| M13 | Refresh and rotation are not audited | `AuthService.cs:119-148` | Add audit rows |
| M14 | Password policy is minimal; register path has no length check | `AuthService.cs:72, :183, :221-239` | One validator, 12+ characters, history and expiry |
| M15 | E-signature `Meaning`, `ActionName`, `SignerRole` are free strings | `BatchesController.cs:175`, `AuthEntities.cs:45-50` | Enums and server validation |
| M16 | Read endpoints for controlled substances, recalls, and CAPAs are open to every role | `PharmaComplianceController.cs:21-23, 38-40, 47-49, 56-58, 70-72` | Restrict by role |
| M17 | Anonymous Neon status leaks exception text | `NeonController.cs:12-13`, `NeonIntegrationService.cs:35-38` | Authorize, or return a generic message |
| M18 | Sealed realtime query uses a possibly empty HMAC key | `NeonIntegrationService.cs:76, 85` (unverified whether HMAC throws) | Refuse to seal when the secret is unset |
| M19 | Tokens held in localStorage (XSS would expose a 7-day refresh token) | `apps/web/src/auth/AuthContext.tsx:27-29, 44-46`, `apps/web/src/api/client.ts:4` | Refresh token in HttpOnly, Secure, SameSite cookie |
| M20 | JSON.parse on localStorage has no try/catch; 401 leaves user set | `AuthContext.tsx:18-20`, `client.ts:14-17` | Guard parse; clear user on 401 |
| M21 | Random 4-digit numbers for orders, shipments, RMAs, GRNs, lots, and compliance IDs can collide | `PickingController.cs:140`, `ShippingReturnsController.cs:77, 255, 278`, `ReceivingController.cs:72, 96`, `PharmaComplianceService.cs:169, 313, 402` | Sequence or GUID-based numbers; retry on collision |
| M22 | Compliance DTOs use `Task<object>` and anonymous types | `PharmaComplianceService.cs:81-97, 318-320` | Typed response records |
| M23 | Business logic lives in controllers and services instead of entities | `PickingController.cs:165-166, 201-204`, `ShippingReturnsController.cs:103-104, 144-151, 355-371`, `BatchesController.cs:194` | Move to `BatchLot`, `Shipment`, `PickOrder` methods |
| M24 | Missing TypeScript enums for serial, serialization level, VVM, recall class, CAPA status | `apps/web/src/types/wms.ts`; `PharmaCompliancePage.tsx:77, 110` uses magic numbers | Add enums matching the backend |
| M25 | No error handling around some mutations; failures surface as unhandled rejections | `ReceivingPage.tsx:51-69`, `PickingPage.tsx:61-63` | Try/catch and user-visible error |
| M26 | Duplicate `DependencyInjection` class names | `InfrastructureServiceCollectionExtensions.cs:14`, `AgentServiceCollectionExtensions.cs:13` | Rename |
| M27 | Duplicate-recall, duplicate-TOR, duplicate-CAPA protections are missing | `PharmaComplianceService.cs:37` and similar | Idempotency keys or state checks |
| M28 | `ExpiryMonitorBackgroundService` writes no explicit audit row (actor unverified) | `ExpiryMonitorBackgroundService.cs` | See H12 |

---

## 7. Low findings

| ID | Finding | Where | Fix |
|---|---|---|---|
| L1 | No database migrations; tables are created at runtime | `Program.cs:164-181` | Adopt EF migrations before first GxP deployment |
| L2 | `AllowedHosts` is `*`; no HTTPS redirection; forwarded headers trusted without known proxies | `appsettings.json:34`, `Program.cs:133-148` | Restrict hosts; add HTTPS redirect; configure proxies |
| L3 | Login timing reveals valid usernames; failed-login audit stores unbounded username | `AuthService.cs:25, 30` | Constant-time path; truncate and validate username |
| L4 | Services registered by hand instead of `[Service]` | `JwtTokenService.cs:12`, `BcryptPasswordHasher.cs:5`, `CurrentUserService.cs:6`, `AuditSaveChangesInterceptor.cs:15`, `SapSyncService.cs:17` | Add `[Service]` |
| L5 | Operations random numbers and missing status guards | `WarehouseOperationsService.cs:97, 149, 223-264` | See M6, M21 |
| L6 | `Shipment.MarkDispatched` generates a `TRK-` number that can be mistaken for a carrier tracking number | `WarehouseEntities.cs:278-280` | Require carrier tracking number or leave blank |
| L7 | Expiry-sweep namespace mismatch | `ExpiryMonitorBackgroundService.cs:3` | Fix namespace (see H12) |

---

## 8. AGENTS.md conformance backlog

AGENTS.md is mandatory. These items violate it:

1. **One public type per file.** Violations include:
   - `App/Models/DTOs/ComplianceDtos.cs` (8 records)
   - `App/Models/DTOs/AuthDtos.cs` (8 records)
   - `App/Models/DTOs/WarehouseDtos.cs` and `FeatureDtos.cs` (many records each)
   - `App/Models/Entities/WarehouseEntities.cs` (about 25 public classes)
   - `App/Models/Entities/AuthEntities.cs` (3 entities)
   - `App/Database/IAppDbContext.cs` (4 contracts)
   - `App/Controllers/AgentsController.cs` (3 public types)
   - `App/Services/Operations/IWarehouseOperationsService.cs` (`UomBreakdown`)
   - `App/Integrations/Sap/ISapErpClient.cs` (`SapPostResult`)
   - `App/Agents/Workflows/PharmaAgentOrchestrator.cs` (`AgentChatResponse`)
   - `App/Attributes/ServiceAttribute.cs` (enum and class)
   - `IBarcodeRfidParser.cs` and `IScanTargetResolver.cs` (unverified)

   Split each into one file per type. Entity splitting is large; do it in its own PR.

2. **Interface-only injection.** Concrete classes injected:
   - `PickingController.cs:77, 84` injects `FefoAllocationService`, which has no interface and no `[Service]`. It sits in the Services root, not a feature folder. Fix: `Services/Fefo/IFefoAllocationService.cs` plus implementation.
   - `AgentsController.cs:15`, `PharmaAgentOrchestrator.cs:15`, `WarehouseTools.cs:19`, `PharmaMcpTools.cs:16`.
   - `AgentServiceCollectionExtensions.cs:73-74` registers `WarehouseTools` and the orchestrator manually.

3. **Primary constructors.** `SapSyncService.cs:17` and `CurrentUserService.cs:6` use classic constructors.

4. **Enums over magic values.** `AuthEntities.cs` free-string fields (see M15), `ExcursionAlert.Status` (C6), serial and VVM enums (M24), and `wms.ts` gaps.

5. **Encapsulated domain behavior.** See M23.

6. **Tests.** AGENTS.md requires tests grouped under `TestCases/<Module>/`. No compliance, operations, or SAP tests exist. The `App.Tests` project is the consolidated test project; AGENTS.md still refers to `PharmaWms.UnitTests` and `PharmaWms.IntegrationTests`, which do not exist. Update AGENTS.md or split the project.

7. **Documentation drift.** AGENTS.md and the architecture doc describe `services/api/PharmaWms.Domain|Application|Infrastructure|Api` projects. The code is one consolidated `App/` project. Update both docs.

---

## 9. Missing features (roadmap)

These are gaps, not defects. Prioritized for a Panacea Biotec pilot.

### 9.1 Regulatory must-haves before GxP use
- **Validation package:** URS, IQ/OQ/PQ, traceability matrix, SOPs, and a validation summary report. Without these, GxP use is hard to justify.
- **Part 11 gaps:** session timeout, password history and expiry, account lockout (H30), periodic access review, and an audit-trail export for inspectors.
- **Immutable audit trail** (C2) with an export.
- **Stock reconciliation and cycle counts** with reason codes and e-signature (H16).
- **Quarantine and status management** that blocks picking, dispatch, and putaway automatically (C1, C5, C7).
- **Backup, restore, and disaster recovery:** tested and documented, tied to Neon branching or snapshots.
- **Database migrations** (L1) so schema changes are versioned and validated.

### 9.2 Regulatory fit for India
Panacea Biotec operates under CDSCO and Schedule M (WHO-GMP) expectations. Confirm with your QA lead which of the following apply, since the current logic is US DSCSA-centric:
- **DSCSA-style serialization:** no GTIN, lot, or expiry decoding from SGTIN; no transaction information, history, or statement records; `SerialStatus.Shipped` is never set (from the compliance review). Confirm whether India track-and-trace requirements apply to your products and what format they need.
- **Recall reporting to CDSCO.** No recall reporting workflow exists.
- **Product-specific cold-chain and TOR limits** (H10).
- **NDPS register** for narcotics (Form-based controlled register). The current dual-custody log does not produce this.
- **Schedule M deviation workflow** beyond the CAPA basics.
- **Vaccine temperature history and VVM reading history** as events, not totals (H10).

The specific clause citations are unverified. Get them from your QA and regulatory team, not from this document.

### 9.3 Operations value
- **Inbound ASN and PO matching** with over and short handling.
- **Mobile scanning UI** for handheld devices. The current scanner page is desktop-oriented.
- **Notifications** by email or SMS for expiry, excursions, and approval requests.
- **Reports:** batch genealogy, stock ledger, CoA and release packets, expiry forecast, temperature history by shipment.
- **Pick, pack, and dispatch documents:** packing lists, GST e-way bills, and invoice integration.
- **Operations hub gaps:** waves linked to pick orders (M7), invoicing for 3PL charges (the UI records a fixed charge), and allocation UI for mode 03/05.

### 9.4 AI and MCP
- **AI agent is a mock by default** (`appsettings.json:13`, Provider "Mock"). Its tools are read-only, so it cannot change compliance data. Before enabling a live model: add guardrails so it can only suggest actions, and log every tool call. The live client path exists but is unverified.
- **MCP server is read-only.** Fix H31 before exposing it to any client beyond you.

---

## 10. Implementation plan (ordered)

Phases are ordered by risk. Each phase should be one or more PRs, with tests, before the next starts.

### Phase 0: Stop the bleeding (first, about 1-2 days)
1. Remove the hard-coded witness password (H7).
2. Remove fabricated regulatory defaults in `ReceivingPage`, `ColdChainPage`, `ScannerPutawayPage`, `ShippingReturnsPage` (H19).
3. Fail startup for non-Development environments without a strong key; remove the committed fallback connection string (H26).
4. Block `read_project_file` from reading `.env*`, `.git`, `bin`, `obj`, and fix the prefix check (H31, M9).
5. Disable anonymous self-signup for GxP deployments (H28).
6. Rotate every committed or seeded credential (H26, H27).
7. Fix the failing test T1 by making the seed deterministic.
8. Commit the uncommitted work in logical batches.

### Phase 1: Core GxP invariants (about 1-2 weeks)
1. Dispatch guard: recalled, on-hold, or rejected batches cannot ship (C1).
2. Audit immutability: database trigger, app-role permissions, SaveChanges guard (C2).
3. Concurrency: concurrency token on `BatchLot`, conditional allocation, transactional pick completion (C3, C7).
4. Transition matrix on `BatchLot` for QA disposition and expiry (C5).
5. Quantity validation: positive quantities everywhere; no negative cycle counts (H24, H16).
6. Movement records for every quantity change (H14).
7. Restocked returns need e-signature and QA checks (C4).
8. Remove default witness and quantity validation; fix stock movement in dual custody (H6).
9. Complete e-signature records with one shared builder (H5, M15).

### Phase 2: Compliance module completion (about 2-3 weeks)
1. Recall: release reservations, e-sign, duplicate guard, customer notifications (H1-H4).
2. CAPA state machine and close UI (H8).
3. TOR: hold on any breach, per-event history, product-specific limits (H9, H10).
4. Kitting and expiry sweep fixes; advisory lock on the background service (H11, H12).
5. Serialization hierarchy rules (H13).
6. Cold-chain excursion lifecycle: resolve endpoint, holds, dispatch blocks (C6).
7. Typed responses and TypeScript enums (M22, M24).

### Phase 3: Receiving, putaway, returns (about 2 weeks)
1. Duplicate receipt guard; UTC handling; date validation (H17).
2. Receipt allocates bin load (H18).
3. Putaway: partial quantity, storage checks for all statuses, single quantity source (H21, H22).
4. QA release goes through putaway validation (H23).
5. Returns linked to original lot and dates (H20).
6. GS1 parser rewrite with golden tests (C8).

### Phase 4: Integrations (about 1-2 weeks)
1. SAP: fail-fast config, real document numbers, idempotency, retry rules, CSRF flow, unique index (H32).
2. Operations hub: charge idempotency, channel reservations, grading guard (M2, M4, M5).
3. Realtime event coverage (M8).

### Phase 5: Security hardening (about 1-2 weeks, can run alongside Phase 1)
1. Lockout and rate limiting (H30).
2. Refresh tokens hashed; reuse revokes the family (H29, M11).
3. Refresh and rotation audited (M13).
4. Password policy (M14).
5. Access token lifetime and token-version claim (M12).
6. Role restrictions on scan and compliance reads (H15, M16).
7. Refresh token moved to HttpOnly cookie (M19).
8. Neon status and realtime secret handling (M17, M18).

### Phase 6: Structure and conformance (ongoing, one PR per area)
1. Split multi-type files (section 8.1).
2. Interfaces and `[Service]` on all services (section 8.2, L4).
3. Move business logic onto entities (M23).
4. Tests under `TestCases/<Module>/` for each phase above.
5. Update AGENTS.md and architecture docs (section 8.7).

### Phase 7: Pilot readiness
1. Validation package (9.1).
2. Migration to EF migrations (L1).
3. Backup and restore drill.
4. Regulatory scope confirmed with QA (9.2).
5. Feature roadmap items (9.3, 9.4).

---

## 11. Test plan (minimum for each phase)

Every fix in Phases 0-2 needs at least one automated test. Use `App.Tests/TestCases/<Module>/`.

| Area | Test |
|---|---|
| Dispatch | Recalled, on-hold, and rejected lots cannot ship |
| Audit | Modify and delete on `AuditLog` throw; app role cannot UPDATE or DELETE |
| Concurrency | Two parallel picks for the last unit: exactly one succeeds |
| Quantities | Negative quantity rejected on ship, return, and cycle count |
| QA transitions | Rejected to Approved rejected; expired to Approved rejected |
| Returns | Restock requires e-signature; recall returns cannot restock |
| GS1 | Golden samples with and without FNC1 |
| Recall | Reservations released; e-signature required; duplicate recall rejected |
| Dual custody | Both signers authenticated; witness role enforced; stock moved |
| CAPA | Re-close rejected; required fields enforced |
| TOR | Quarantine breach holds the batch |
| Expiry sweep | OnHold batches expire; idempotent run |
| SAP | Duplicate GRN rejected; mock fallback blocked in Production config |
| Auth | Lockout after N failures; refresh reuse revokes family |

Also run before every merge: `dotnet build PharmaWms.sln`, `dotnet test PharmaWms.sln`, and `npm run build` in `apps/web`, per AGENTS.md section 4.

---

## 12. Decisions needed from you

These affect the implementation. I did not decide them.

1. **Self-signup:** disable entirely for GxP deployments, or keep with Admin approval?
2. **Recall reporting:** which CDSCO or internal process should the recall module follow?
3. **Serialization:** does Panacea Biotec's India product scope require serialization, and in which format?
4. **Narcotics:** which NDPS register format do you use?
5. **SAP:** which S/4HANA endpoint (sandbox or production) will be used first, and does it require CSRF tokens?
6. **Demo data:** keep demo seeding for development only, or remove it entirely?
7. **Migrations:** adopt EF migrations now, before more schema changes?
8. **Commit strategy:** should the uncommitted modules be split into one PR per module?

---

## Appendix A: What is already correct (verified)

- Password hashing: BCrypt, work factor 11.
- PasswordHash and Embedding excluded from audit JSON.
- Refresh tokens: 64 random bytes; rotation revokes the old token.
- Password change and logout revoke refresh tokens.
- JWT validation: issuer, audience, lifetime, signing key.
- Production startup throws on missing connection string or weak key.
- Login returns a generic error.
- Self-signup forced to WarehouseOperator; Register is Admin-only.
- E-signature on QA disposition: reason required, password verified, signature and audit written.
- FEFO allocation filters Approved, positive quantity, and unexpired batches; orders by expiry; throws on insufficient stock.
- Receipts start in Quarantine and require positive quantity.
- GRN, batch, shipment, RMA, and order numbers have unique indexes.
- Shipment creation enforces Approved status and sufficient quantity.
- Return creation quarantines stock with a movement.
- Dispatch writes a Dispatch movement per line.
- Cold-chain excursion detection and alert creation are correct.
- All frontend API URLs and HTTP verbs match controller routes.
- `wms.ts` enums match `PharmaEnums.cs` for batch status, scan type, scan action, return type, return condition, and return status.
- Realtime event name matches the notifier; `WarehouseHub` requires auth.
- Unrecognized scans are recorded with `IsSuccess=false`.
- Error handling returns a generic 500 and logs the real exception.
- Swagger enabled only in Development; CORS uses an explicit origin list.
- `.env` is gitignored and not tracked.
- MCP server exposes no write tools.
- Agent guardrail: tools are read-only and cannot mutate compliance data.

---

## Appendix B: Unverified items

- Whether `AuditLog` rows added during `SavingChanges` persist in the same batch.
- Whether HMACSHA256 with an empty key throws (M18).
- Default ForwardedHeaders behavior (L2).
- Whether the realtime service verifies the sealed query signature.
- Whether `.env` secrets appear in git history (run `git log -p -- .env` to check; do not paste output anywhere shared).
- SAP CSRF requirements and HttpClient registration for `SapErpClient`.
- Whether `SapErpClient` fallback to mock occurs in Production (H32).
- Neon isolation level (assumed READ COMMITTED).
- DbSeeder zone temperature ranges.
- Cause of failing test T1.
- Enum binding for numeric vs string JSON.
- `DateTime.Kind` handling for expiry with Npgsql.
- Whether the expiry background service audit records a user.
- Frontend error semantics in `apiFetch`.
- Whether `IBarcodeRfidParser.cs` and `IScanTargetResolver.cs` contain multiple types.
- Whether any UI calls `/api/sap/sync-grn`.
- Whether `ClientCode` has a unique index (M3).

---

## Appendix C: Review coverage

| Area | Status |
|---|---|
| Auth, security, data layer, config | Reviewed (read-only) |
| Core warehouse modules (inventory, scanning, putaway, receiving, picking, batches, cold chain, shipping, returns) | Reviewed (read-only) |
| Pharma and vaccine GxP compliance | Reviewed (read-only) |
| Operations hub, SAP, AI agents, MCP, frontend shell | Reviewed (read-only) |
| Build and test | Run: build passes; 16 of 17 tests pass |

Re-verify each Critical and High item with a failing test before fixing it. Some line references were produced by reading code and may have drifted.
