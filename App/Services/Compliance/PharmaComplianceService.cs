using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PharmaWms.Application.Common.Exceptions;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Application.DTOs;
using PharmaWms.Domain.Attributes;
using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Application.Services.Compliance;

[Service]
public sealed class PharmaComplianceService(
    IAppDbContext db,
    IPasswordHasher hasher,
    IInventoryRealtimeNotifier notifier) : IPharmaComplianceService
{
    public async Task<object> AggregateSerialsAsync(AggregateSerialsRequest req, CancellationToken ct = default)
    {
        var batch = await db.BatchLots.FirstOrDefaultAsync(b => b.Id == req.BatchLotId, ct)
            ?? throw new NotFoundDomainException(nameof(BatchLot), req.BatchLotId);

        var parent = await db.SerializedUnits.FirstOrDefaultAsync(s => s.Sgtin == req.ParentSgtin.Trim(), ct);
        if (parent is null)
        {
            parent = new SerializedUnit
            {
                Sgtin = req.ParentSgtin.Trim(),
                BatchLotId = batch.Id,
                Level = req.ParentLevel,
                Status = SerialStatus.Active
            };
            db.SerializedUnits.Add(parent);
        }

        var linkedCount = 0;
        foreach (var childCode in req.ChildSgtins.Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim()).Distinct())
        {
            var child = await db.SerializedUnits.FirstOrDefaultAsync(s => s.Sgtin == childCode, ct);
            if (child is null)
            {
                db.SerializedUnits.Add(new SerializedUnit
                {
                    Sgtin = childCode,
                    BatchLotId = batch.Id,
                    Level = req.ChildLevel,
                    Status = SerialStatus.Active,
                    ParentSerial = parent
                });
                linkedCount++;
            }
            else if (child.ParentSerialId.HasValue && child.ParentSerialId != parent.Id)
            {
                throw new DomainException($"Serial {childCode} is already aggregated under another parent.", "ALREADY_AGGREGATED");
            }
            else if (child.ParentSerialId != parent.Id)
            {
                child.ParentSerial = parent;
                linkedCount++;
            }
        }

        await db.SaveChangesAsync(ct);
        return new { ParentSgtin = parent.Sgtin, Level = parent.Level.ToString(), ChildCount = linkedCount };
    }

    public async Task<object> GetSerialHierarchyAsync(string sgtin, CancellationToken ct = default)
    {
        var unit = await db.SerializedUnits
            .Include(s => s.BatchLot).ThenInclude(b => b.Material)
            .Include(s => s.Children)
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Sgtin == sgtin.Trim(), ct)
            ?? throw new NotFoundDomainException(nameof(SerializedUnit), sgtin);

        return new
        {
            unit.Id,
            unit.Sgtin,
            Level = unit.Level.ToString(),
            Status = unit.Status.ToString(),
            BatchNumber = unit.BatchLot.BatchNumber,
            MaterialSku = unit.BatchLot.Material.Sku,
            Children = unit.Children.Select(c => new { c.Id, c.Sgtin, Level = c.Level.ToString(), Status = c.Status.ToString() })
        };
    }

    public async Task<object> VerifyOrDecommissionSerialAsync(string sgtin, VerifyDecommissionSerialRequest req, CancellationToken ct = default)
    {
        var unit = await db.SerializedUnits
            .Include(s => s.Children)
            .FirstOrDefaultAsync(s => s.Sgtin == sgtin.Trim(), ct)
            ?? throw new NotFoundDomainException(nameof(SerializedUnit), sgtin);

        if (unit.Status == SerialStatus.Decommissioned)
            throw new DomainException($"Serial {sgtin} is already decommissioned.", "ALREADY_DECOMMISSIONED");

        unit.Status = req.TargetStatus;
        var childrenUpdated = 0;
        foreach (var child in unit.Children)
        {
            if (child.Status == SerialStatus.Shipped)
                continue;
            child.Status = req.TargetStatus;
            childrenUpdated++;
        }

        await db.SaveChangesAsync(ct);
        return new { unit.Sgtin, Status = unit.Status.ToString(), ChildrenUpdated = childrenUpdated };
    }

    public async Task<object> RecordTorExposureAsync(Guid batchLotId, RecordTorRequest req, string username, CancellationToken ct = default)
    {
        var batch = await db.BatchLots.FirstOrDefaultAsync(b => b.Id == batchLotId, ct)
            ?? throw new NotFoundDomainException(nameof(BatchLot), batchLotId);

        var breached = batch.RecordTorExposure(req.ExposureMinutes, req.UpdatedVvmStage);

        db.AuditLogs.Add(new AuditLog
        {
            Username = username,
            Action = AuditAction.Update,
            EntityName = nameof(BatchLot),
            EntityId = batch.Id.ToString(),
            Reason = $"TOR exposure +{req.ExposureMinutes}m (Total: {batch.AccumulatedTorMinutes}m, VVM: {batch.VvmStage})"
        });

        await db.SaveChangesAsync(ct);

        if (breached)
        {
            await notifier.BroadcastInventoryChangedAsync(
                "VaccineTorBreach",
                nameof(BatchLot),
                batch.Id.ToString(),
                $"Batch {batch.BatchNumber} placed OnHold due to TOR/VVM breach",
                ct: ct);
        }

        return new
        {
            batch.Id,
            batch.BatchNumber,
            Status = batch.Status.ToString(),
            VvmStage = batch.VvmStage.ToString(),
            batch.AccumulatedTorMinutes,
            batch.MaxTorMinutes,
            Breached = breached
        };
    }

    public async Task<object> ExecuteBatchRecallAsync(ExecuteRecallRequest req, string username, CancellationToken ct = default)
    {
        if (await db.BatchRecalls.AnyAsync(r => r.BatchLotId == req.BatchLotId, ct))
            throw new DomainException("An active recall already exists for this batch.", "DUPLICATE_RECALL");

        var batch = await db.BatchLots
            .Include(b => b.StorageBin)
            .FirstOrDefaultAsync(b => b.Id == req.BatchLotId, ct)
            ?? throw new NotFoundDomainException(nameof(BatchLot), req.BatchLotId);

        if (req.ESignature is not null)
        {
            if (string.IsNullOrWhiteSpace(req.ESignature.Reason))
                throw new DomainException("E-signature reason is required for recall.", "ESIGN_REASON_REQUIRED");
            var initiator = await db.Users.FirstOrDefaultAsync(u => u.Username == username && u.IsActive, ct)
                ?? throw new UnauthorizedDomainException();
            if (!hasher.Verify(req.ESignature.Password, initiator.PasswordHash))
                throw new UnauthorizedDomainException("Invalid e-signature password.");
            db.ESignatures.Add(ESignatureRecord.Create(
                initiator, "BATCH_RECALL", nameof(BatchRecall), batch.Id, req.ESignature.Meaning, req.ESignature.Reason));
        }

        batch.Status = BatchStatus.OnHold;
        batch.QaDispositionNotes = $"RECALLED ({req.ClassLevel}): {req.Reason}";
        if (batch.StorageBin != null)
            batch.StorageBin.IsLocked = true;

        var affectedPickOrders = await db.PickOrders
            .Include(o => o.Lines)
            .Where(o => o.Status != PickOrderStatus.Completed && o.Status != PickOrderStatus.Cancelled &&
                        o.Lines.Any(l => l.AllocatedBatchId == batch.Id))
            .ToListAsync(ct);

        foreach (var order in affectedPickOrders)
        {
            order.Status = PickOrderStatus.Cancelled;
            foreach (var line in order.Lines.Where(l => l.AllocatedBatchId == batch.Id))
            {
                var rel = Math.Min(batch.ReservedQuantity, line.RequestedQuantity);
                batch.ReservedQuantity -= rel;
                batch.AvailableQuantity += rel;
            }
        }

        var affectedCustomers = await db.ShipmentLines
            .Include(sl => sl.Shipment)
            .AsNoTracking()
            .Where(sl => sl.BatchLotId == batch.Id && sl.Shipment.Status != ShipmentStatus.Cancelled)
            .Select(sl => new { sl.Shipment.ShipmentNumber, sl.Shipment.CustomerName, sl.Quantity, sl.Shipment.DispatchedAtUtc })
            .ToListAsync(ct);

        var recall = new BatchRecall
        {
            RecallNumber = $"RCL-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(100, 999)}",
            BatchLotId = batch.Id,
            ClassLevel = req.ClassLevel,
            Reason = req.Reason.Trim(),
            AffectedCustomersJson = JsonSerializer.Serialize(affectedCustomers),
            CancelledPickOrdersCount = affectedPickOrders.Count,
            UnitsFrozen = batch.AvailableQuantity + batch.ReservedQuantity,
            InitiatedBy = username
        };

        db.BatchRecalls.Add(recall);
        db.AuditLogs.Add(new AuditLog
        {
            Username = username,
            Action = AuditAction.Update,
            EntityName = nameof(BatchRecall),
            EntityId = batch.Id.ToString(),
            Reason = $"Executed {recall.RecallNumber} ({req.ClassLevel}) on {batch.BatchNumber}"
        });

        await db.SaveChangesAsync(ct);

        await notifier.BroadcastInventoryChangedAsync(
            "BatchRecallExecuted",
            nameof(BatchRecall),
            recall.Id.ToString(),
            $"RECALL {recall.RecallNumber}: {batch.BatchNumber} frozen ({recall.UnitsFrozen} units)",
            ct: ct);

        return new
        {
            recall.Id,
            recall.RecallNumber,
            BatchNumber = batch.BatchNumber,
            ClassLevel = recall.ClassLevel.ToString(),
            recall.UnitsFrozen,
            recall.CancelledPickOrdersCount,
            AffectedShipments = affectedCustomers
        };
    }

    public async Task<object> GetRecallsAsync(CancellationToken ct = default)
    {
        return await db.BatchRecalls
            .Include(r => r.BatchLot)
            .AsNoTracking()
            .OrderByDescending(r => r.InitiatedAtUtc)
            .Select(r => new
            {
                r.Id,
                r.RecallNumber,
                BatchNumber = r.BatchLot.BatchNumber,
                ClassLevel = r.ClassLevel.ToString(),
                r.Reason,
                r.UnitsFrozen,
                r.CancelledPickOrdersCount,
                r.AffectedCustomersJson,
                r.InitiatedAtUtc,
                r.InitiatedBy
            })
            .ToListAsync(ct);
    }

    public async Task<object> RecordDualCustodyAsync(DualCustodyMovementRequest req, string primaryOperator, CancellationToken ct = default)
    {
        if (req.Quantity <= 0)
            throw new DomainException("Dual-custody quantity must be positive.", "INVALID_QUANTITY");

        if (string.Equals(req.WitnessUsername.Trim(), primaryOperator, StringComparison.OrdinalIgnoreCase))
            throw new DomainException("Dual-custody witness must be a different user than the primary operator.", "SAME_WITNESS");

        if (!string.IsNullOrWhiteSpace(req.PrimaryPassword))
        {
            var primaryUser = await db.Users.FirstOrDefaultAsync(u => u.Username == primaryOperator && u.IsActive, ct)
                ?? throw new UnauthorizedDomainException("Primary operator not found or inactive.");
            if (!hasher.Verify(req.PrimaryPassword, primaryUser.PasswordHash))
                throw new UnauthorizedDomainException("Invalid primary operator password.");
        }

        var witness = await db.Users.FirstOrDefaultAsync(u => u.Username == req.WitnessUsername.Trim() && u.IsActive, ct)
            ?? throw new UnauthorizedDomainException("Witness user not found or inactive.");

        if (witness.Role is not (UserRole.QaOfficer or UserRole.WarehouseManager or UserRole.Admin))
            throw new DomainException("Witness must hold QaOfficer, WarehouseManager, or Admin role.", "INVALID_WITNESS_ROLE");

        if (!hasher.Verify(req.WitnessPassword, witness.PasswordHash))
        {
            db.AuditLogs.Add(new AuditLog
            {
                UserId = witness.Id.ToString(),
                Username = witness.Username,
                Action = AuditAction.LoginFailed,
                EntityName = nameof(ControlledSubstanceLog),
                EntityId = req.BatchLotId.ToString(),
                Reason = "Failed dual-custody witness password verification"
            });
            await db.SaveChangesAsync(ct);
            throw new UnauthorizedDomainException("Invalid witness password for 2-person verification.");
        }

        var batch = await db.BatchLots
            .Include(b => b.Material)
            .FirstOrDefaultAsync(b => b.Id == req.BatchLotId, ct)
            ?? throw new NotFoundDomainException(nameof(BatchLot), req.BatchLotId);

        var sig = ESignatureRecord.Create(
            witness,
            $"DUAL_CUSTODY_{req.ActionType}",
            nameof(ControlledSubstanceLog),
            batch.Id,
            "DualCustodyWitness",
            req.Reason);
        db.ESignatures.Add(sig);

        var log = new ControlledSubstanceLog
        {
            BatchLotId = batch.Id,
            ActionType = req.ActionType.Trim(),
            Quantity = req.Quantity,
            PrimaryOperator = primaryOperator,
            WitnessUsername = witness.Username,
            WitnessSignatureId = sig.Id,
            Reason = req.Reason.Trim()
        };
        db.ControlledSubstanceLogs.Add(log);

        await db.SaveChangesAsync(ct);
        return new { log.Id, BatchNumber = batch.BatchNumber, log.PrimaryOperator, log.WitnessUsername, log.Quantity };
    }

    public async Task<object> GetControlledLogsAsync(CancellationToken ct = default)
    {
        return await db.ControlledSubstanceLogs
            .Include(l => l.BatchLot)
            .AsNoTracking()
            .OrderByDescending(l => l.RecordedAtUtc)
            .Select(l => new
            {
                l.Id,
                BatchNumber = l.BatchLot.BatchNumber,
                l.ActionType,
                l.Quantity,
                l.PrimaryOperator,
                l.WitnessUsername,
                l.Reason,
                l.RecordedAtUtc
            })
            .ToListAsync(ct);
    }

    public async Task<object> AssembleVaccineKitAsync(AssembleVaccineKitRequest req, string username, CancellationToken ct = default)
    {
        if (req.VaccineBatchId == req.DiluentBatchId)
            throw new DomainException("Vaccine and diluent batches must be different lots.", "SAME_LOT_KIT");
        if (req.DosesPerKit <= 0 || req.KitsCount <= 0)
            throw new DomainException("DosesPerKit and KitsCount must be positive.", "INVALID_QUANTITY");

        var vax = await db.BatchLots.FirstOrDefaultAsync(b => b.Id == req.VaccineBatchId, ct)
            ?? throw new NotFoundDomainException(nameof(BatchLot), req.VaccineBatchId);
        var dil = await db.BatchLots.FirstOrDefaultAsync(b => b.Id == req.DiluentBatchId, ct)
            ?? throw new NotFoundDomainException(nameof(BatchLot), req.DiluentBatchId);

        var now = DateTime.UtcNow;
        if (vax.Status != BatchStatus.Approved || dil.Status != BatchStatus.Approved)
            throw new DomainException("Both vaccine and diluent batches must be QA Approved.", "KIT_BATCH_NOT_APPROVED");
        if (vax.ExpiryDateUtc <= now || dil.ExpiryDateUtc <= now)
            throw new DomainException("Cannot assemble kits from expired vaccine or diluent batches.", "KIT_BATCH_EXPIRED");

        var requiredUnits = (decimal)(req.DosesPerKit * req.KitsCount);
        if (vax.AvailableQuantity < requiredUnits || dil.AvailableQuantity < req.KitsCount)
            throw new DomainException("Insufficient vaccine doses or diluent units for kitting.", "INSUFFICIENT_KIT_STOCK");

        vax.AvailableQuantity -= requiredUnits;
        vax.ReservedQuantity += requiredUnits;
        dil.AvailableQuantity -= req.KitsCount;
        dil.ReservedQuantity += req.KitsCount;

        var kit = new VaccineKitBundle
        {
            KitNumber = $"KIT-{DateTime.UtcNow:yyMMdd}-{Random.Shared.Next(100, 999)}",
            VaccineBatchId = vax.Id,
            DiluentBatchId = dil.Id,
            DosesPerKit = req.DosesPerKit,
            KitsAssembled = req.KitsCount
        };
        db.VaccineKitBundles.Add(kit);

        await db.SaveChangesAsync(ct);
        return new { kit.Id, kit.KitNumber, VaccineBatch = vax.BatchNumber, DiluentBatch = dil.BatchNumber, kit.KitsAssembled };
    }

    public async Task<object> GetVaccineKitsAsync(CancellationToken ct = default)
    {
        return await db.VaccineKitBundles
            .Include(k => k.VaccineBatch)
            .Include(k => k.DiluentBatch)
            .AsNoTracking()
            .OrderByDescending(k => k.AssembledAtUtc)
            .Select(k => new
            {
                k.Id,
                k.KitNumber,
                VaccineBatch = k.VaccineBatch.BatchNumber,
                DiluentBatch = k.DiluentBatch.BatchNumber,
                k.DosesPerKit,
                k.KitsAssembled,
                k.AssembledAtUtc
            })
            .ToListAsync(ct);
    }

    public async Task<object> RunExpiryAndRetestSweepAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var expired = await db.BatchLots
            .Include(b => b.StorageBin)
            .Where(b => b.Status != BatchStatus.Expired &&
                        b.Status != BatchStatus.Exhausted &&
                        b.ExpiryDateUtc <= now)
            .ToListAsync(ct);

        foreach (var b in expired)
        {
            b.Status = BatchStatus.Expired;
            if (b.ReservedQuantity > 0)
            {
                b.AvailableQuantity += b.ReservedQuantity;
                b.ReservedQuantity = 0m;
            }
        }

        var retestDue = await db.BatchLots
            .Where(b => b.Status == BatchStatus.Approved &&
                        b.RetestDateUtc.HasValue &&
                        b.RetestDateUtc.Value <= now)
            .ToListAsync(ct);

        foreach (var b in retestDue)
        {
            b.Status = BatchStatus.OnHold;
            b.QaDispositionNotes = "Auto-held: Retest date reached";
        }

        if (expired.Count > 0 || retestDue.Count > 0)
            await db.SaveChangesAsync(ct);

        return new { ExpiredCount = expired.Count, RetestHeldCount = retestDue.Count, CheckedAtUtc = now };
    }

    public async Task<object> GetCapasAsync(CancellationToken ct = default)
    {
        return await db.DeviationCapas
            .Include(c => c.BatchLot)
            .AsNoTracking()
            .OrderByDescending(c => c.CreatedAtUtc)
            .Select(c => new
            {
                c.Id,
                c.CapaNumber,
                c.Title,
                c.SourceType,
                BatchNumber = c.BatchLot != null ? c.BatchLot.BatchNumber : null,
                c.Description,
                c.RootCause,
                c.CorrectiveAction,
                c.PreventiveAction,
                Status = c.Status.ToString(),
                c.ClosedBy,
                c.ClosedAtUtc
            })
            .ToListAsync(ct);
    }

    public async Task<object> CreateCapaAsync(CreateCapaRequest req, CancellationToken ct = default)
    {
        var capa = new DeviationCapa
        {
            CapaNumber = $"CAPA-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(100, 999)}",
            Title = req.Title.Trim(),
            SourceType = req.SourceType.Trim(),
            SourceId = req.SourceId,
            BatchLotId = req.BatchLotId,
            Description = req.Description.Trim(),
            Status = CapaStatus.Open
        };
        db.DeviationCapas.Add(capa);
        await db.SaveChangesAsync(ct);
        return new { capa.Id, capa.CapaNumber, Status = capa.Status.ToString() };
    }

    public async Task<object> CloseCapaAsync(Guid capaId, CloseCapaRequest req, string qaUsername, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.RootCause) ||
            string.IsNullOrWhiteSpace(req.CorrectiveAction) ||
            string.IsNullOrWhiteSpace(req.PreventiveAction))
        {
            throw new DomainException("RootCause, CorrectiveAction, and PreventiveAction are required to close a CAPA.", "CAPA_FIELDS_REQUIRED");
        }

        var capa = await db.DeviationCapas.FirstOrDefaultAsync(c => c.Id == capaId, ct)
            ?? throw new NotFoundDomainException(nameof(DeviationCapa), capaId);

        if (capa.Status == CapaStatus.Closed)
            throw new DomainException($"CAPA {capa.CapaNumber} is already closed.", "CAPA_ALREADY_CLOSED");

        var qaUser = await db.Users.FirstOrDefaultAsync(u => u.Username == qaUsername && u.IsActive, ct)
            ?? throw new UnauthorizedDomainException("QA user not found.");

        if (!hasher.Verify(req.QaPassword, qaUser.PasswordHash))
            throw new UnauthorizedDomainException("Invalid QA e-signature password.");

        var sig = ESignatureRecord.Create(
            qaUser,
            "CAPA_CLOSE",
            nameof(DeviationCapa),
            capa.Id,
            "CapaClosureApproval",
            $"Closed {capa.CapaNumber}: {req.RootCause}");
        db.ESignatures.Add(sig);

        capa.Close(req.RootCause.Trim(), req.CorrectiveAction.Trim(), req.PreventiveAction.Trim(), qaUsername, sig.Id);
        await db.SaveChangesAsync(ct);

        return new { capa.Id, capa.CapaNumber, Status = capa.Status.ToString(), capa.ClosedAtUtc };
    }
}
