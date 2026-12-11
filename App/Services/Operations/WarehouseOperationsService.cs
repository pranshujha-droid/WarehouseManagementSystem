using Microsoft.EntityFrameworkCore;
using PharmaWms.Application.Common.Exceptions;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Application.DTOs;
using PharmaWms.Domain.Attributes;
using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Application.Services.Operations;

[Service]
public sealed class WarehouseOperationsService(
    IAppDbContext db,
    IInventoryRealtimeNotifier notifier) : IWarehouseOperationsService
{
    public async Task<object> AllocateWithRulesAsync(AllocateWithRulesRequest req, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var minExpiry = now.AddDays(Math.Max(0, req.MinShelfLifeDays));

        var query = db.BatchLots
            .Include(b => b.Material)
            .Include(b => b.StorageBin)
            .AsNoTracking()
            .Where(b => b.MaterialId == req.MaterialId &&
                        b.Status == BatchStatus.Approved &&
                        b.AvailableQuantity > 0 &&
                        b.ExpiryDateUtc >= minExpiry);

        if (req.MaxMrp.HasValue)
            query = query.Where(b => b.Mrp <= req.MaxMrp.Value);

        if (req.ClientTenantId.HasValue)
            query = query.Where(b => b.ClientTenantId == req.ClientTenantId.Value);

        query = req.Policy switch
        {
            AllocationPolicy.Fifo => query.OrderBy(b => b.ManufacturedDateUtc),
            AllocationPolicy.Lifo => query.OrderByDescending(b => b.ManufacturedDateUtc),
            _ => query.OrderBy(b => b.ExpiryDateUtc)
        };

        var candidates = await query.ToListAsync(ct);
        var allocations = new List<object>();
        var remaining = req.Quantity;

        foreach (var batch in candidates)
        {
            if (remaining <= 0) break;
            var take = Math.Min(batch.AvailableQuantity, remaining);
            remaining -= take;
            allocations.Add(new
            {
                batch.Id,
                batch.BatchNumber,
                batch.Mrp,
                batch.ExpiryDateUtc,
                BinCode = batch.StorageBin?.BinCode,
                AllocatedQuantity = take,
                PolicyApplied = req.Policy.ToString()
            });
        }

        if (remaining > 0)
            throw new DomainException(
                $"Insufficient eligible stock matching MRP/shelf-life rules. Short by {remaining:0.##}.",
                "INSUFFICIENT_ELIGIBLE_STOCK");

        return new { req.MaterialId, req.Quantity, Policy = req.Policy.ToString(), Allocations = allocations };
    }

    public async Task<object> GetWavesAsync(CancellationToken ct = default)
    {
        return await db.WavePlans
            .AsNoTracking()
            .OrderBy(w => w.SlaPriority)
            .ThenBy(w => w.CutOffUtc)
            .Select(w => new
            {
                w.Id,
                w.WaveNumber,
                Channel = w.Channel.ToString(),
                w.RouteOrBeatCode,
                w.SlaPriority,
                w.CutOffUtc,
                Status = w.Status.ToString(),
                w.OrderCount,
                w.Notes
            })
            .ToListAsync(ct);
    }

    public async Task<object> CreateWaveAsync(CreateWaveRequest req, CancellationToken ct = default)
    {
        var wave = new WavePlan
        {
            WaveNumber = $"WAVE-{DateTime.UtcNow:yyMMdd}-{Random.Shared.Next(100, 999)}",
            Channel = req.Channel,
            RouteOrBeatCode = req.RouteOrBeatCode,
            SlaPriority = req.SlaPriority,
            CutOffUtc = req.CutOffUtc,
            OrderCount = req.OrderCount,
            Notes = req.Notes,
            Status = WaveStatus.Planned
        };

        db.WavePlans.Add(wave);
        await db.SaveChangesAsync(ct);
        return new { wave.Id, wave.WaveNumber, Status = wave.Status.ToString() };
    }

    public async Task<object> ReleaseWaveAsync(Guid waveId, CancellationToken ct = default)
    {
        var wave = await db.WavePlans.FirstOrDefaultAsync(w => w.Id == waveId, ct)
            ?? throw new NotFoundDomainException(nameof(WavePlan), waveId);

        wave.Release();
        await db.SaveChangesAsync(ct);
        await notifier.BroadcastInventoryChangedAsync("WaveReleased", nameof(WavePlan), wave.Id.ToString(), $"Wave {wave.WaveNumber} released", ct: ct);
        return new { wave.Id, wave.WaveNumber, Status = wave.Status.ToString() };
    }

    public async Task<object> GetReplenishmentsAsync(CancellationToken ct = default)
    {
        return await db.ReplenishmentTasks
            .Include(r => r.Material)
            .AsNoTracking()
            .OrderByDescending(r => r.CreatedAtUtc)
            .Select(r => new
            {
                r.Id,
                r.TaskNumber,
                MaterialSku = r.Material.Sku,
                MaterialName = r.Material.Name,
                r.FromZoneOrBin,
                r.ToPickFaceOrLine,
                r.RequestedQuantity,
                r.TriggerSource,
                Status = r.Status.ToString(),
                r.CompletedAtUtc
            })
            .ToListAsync(ct);
    }

    public async Task<object> CreateReplenishmentAsync(CreateReplenishmentRequest req, CancellationToken ct = default)
    {
        var task = new ReplenishmentTask
        {
            TaskNumber = $"RPL-{DateTime.UtcNow:yyMMdd}-{Random.Shared.Next(100, 999)}",
            MaterialId = req.MaterialId,
            FromZoneOrBin = req.FromZoneOrBin,
            ToPickFaceOrLine = req.ToPickFaceOrLine,
            RequestedQuantity = req.RequestedQuantity,
            TriggerSource = req.TriggerSource
        };
        db.ReplenishmentTasks.Add(task);
        await db.SaveChangesAsync(ct);
        return new { task.Id, task.TaskNumber, Status = task.Status.ToString() };
    }

    public async Task<object> CompleteReplenishmentAsync(Guid taskId, CancellationToken ct = default)
    {
        var task = await db.ReplenishmentTasks.FirstOrDefaultAsync(t => t.Id == taskId, ct)
            ?? throw new NotFoundDomainException(nameof(ReplenishmentTask), taskId);

        task.MarkCompleted();
        await db.SaveChangesAsync(ct);
        return new { task.Id, task.TaskNumber, Status = task.Status.ToString(), task.CompletedAtUtc };
    }

    public async Task<object> TraceBatchGenealogyAsync(Guid batchLotId, CancellationToken ct = default)
    {
        var batch = await db.BatchLots
            .Include(b => b.Material)
            .Include(b => b.StorageBin).ThenInclude(bin => bin!.Zone)
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == batchLotId, ct)
            ?? throw new NotFoundDomainException(nameof(BatchLot), batchLotId);

        var grn = batch.GrnId.HasValue
            ? await db.GoodsReceiptNotes.AsNoTracking().FirstOrDefaultAsync(g => g.Id == batch.GrnId.Value, ct)
            : null;

        var movements = await db.InventoryMovements
            .AsNoTracking()
            .Where(m => m.BatchLotId == batchLotId)
            .OrderBy(m => m.PerformedAtUtc)
            .Select(m => new { MovementType = m.MovementType.ToString(), m.Quantity, m.ReferenceNumber, m.PerformedBy, m.PerformedAtUtc, m.Notes })
            .ToListAsync(ct);

        var picks = await db.PickOrderLines
            .Include(p => p.PickOrder)
            .AsNoTracking()
            .Where(p => p.AllocatedBatchId == batchLotId)
            .Select(p => new { p.PickOrder.OrderNumber, p.PickOrder.ProductionBatchRef, p.PickOrder.Destination, p.PickedQuantity })
            .ToListAsync(ct);

        var shipments = await db.ShipmentLines
            .Include(s => s.Shipment)
            .AsNoTracking()
            .Where(s => s.BatchLotId == batchLotId)
            .Select(s => new { s.Shipment.ShipmentNumber, s.Shipment.CustomerName, Status = s.Shipment.Status.ToString(), s.Quantity })
            .ToListAsync(ct);

        return new
        {
            Batch = new { batch.Id, batch.BatchNumber, batch.SupplierLotNumber, Material = batch.Material.Sku, Status = batch.Status.ToString(), CurrentBin = batch.StorageBin?.BinCode },
            SourceGrn = grn != null ? new { grn.GrnNumber, grn.SupplierName, grn.PurchaseOrderNumber, grn.ReceivedAtUtc } : null,
            Movements = movements,
            ProductionPicks = picks,
            OutboundShipments = shipments
        };
    }

    public UomBreakdown BreakdownUom(decimal totalUnits, decimal unitsPerCase, decimal unitsPerInnerPack)
    {
        var caseSize = unitsPerCase > 0 ? unitsPerCase : 1m;
        var innerSize = unitsPerInnerPack > 0 ? unitsPerInnerPack : 1m;

        var cases = (int)Math.Floor(totalUnits / caseSize);
        var remAfterCases = totalUnits - (cases * caseSize);
        var inners = (int)Math.Floor(remAfterCases / innerSize);
        var loose = remAfterCases - (inners * innerSize);

        return new UomBreakdown(cases, inners, loose);
    }

    public async Task<object> GetClientsAsync(CancellationToken ct = default)
    {
        return await db.ClientTenants
            .Include(c => c.ActivityCharges)
            .AsNoTracking()
            .OrderBy(c => c.ClientCode)
            .Select(c => new
            {
                c.Id,
                c.ClientCode,
                c.Name,
                AllocationPolicy = c.AllocationPolicy.ToString(),
                c.MinShelfLifeDays,
                c.StorageRatePerKgDay,
                c.PickRatePerUnit,
                TotalBilledAmount = c.ActivityCharges.Sum(a => a.TotalAmount),
                RecentCharges = c.ActivityCharges.OrderByDescending(a => a.RecordedAtUtc).Take(5).Select(a => new
                {
                    a.Id,
                    ActivityType = a.ActivityType.ToString(),
                    a.ReferenceNumber,
                    a.Quantity,
                    a.UnitRate,
                    a.TotalAmount,
                    a.RecordedAtUtc
                })
            })
            .ToListAsync(ct);
    }

    public async Task<object> CreateClientAsync(CreateClientTenantRequest req, CancellationToken ct = default)
    {
        var client = new ClientTenant
        {
            ClientCode = req.ClientCode.Trim().ToUpperInvariant(),
            Name = req.Name.Trim(),
            AllocationPolicy = req.AllocationPolicy,
            MinShelfLifeDays = req.MinShelfLifeDays,
            StorageRatePerKgDay = req.StorageRatePerKgDay,
            PickRatePerUnit = req.PickRatePerUnit
        };
        db.ClientTenants.Add(client);
        await db.SaveChangesAsync(ct);
        return new { client.Id, client.ClientCode, client.Name };
    }

    public async Task<object> RecordClientChargeAsync(RecordClientChargeRequest req, CancellationToken ct = default)
    {
        var client = await db.ClientTenants.FirstOrDefaultAsync(c => c.Id == req.ClientTenantId, ct)
            ?? throw new NotFoundDomainException(nameof(ClientTenant), req.ClientTenantId);

        var unitRate = req.ActivityType == BillableActivityType.StorageDaily
            ? client.StorageRatePerKgDay
            : client.PickRatePerUnit;

        var charge = new ClientActivityCharge
        {
            ClientTenantId = client.Id,
            ActivityType = req.ActivityType,
            ReferenceNumber = req.ReferenceNumber,
            Quantity = req.Quantity,
            UnitRate = unitRate,
            TotalAmount = Math.Round(req.Quantity * unitRate, 2)
        };

        db.ClientActivityCharges.Add(charge);
        await db.SaveChangesAsync(ct);
        return new { charge.Id, charge.TotalAmount, ActivityType = charge.ActivityType.ToString() };
    }

    public async Task<object> GetChannelReservationsAsync(CancellationToken ct = default)
    {
        return await db.ChannelReservations
            .Include(r => r.Material)
            .AsNoTracking()
            .OrderBy(r => r.PriorityOrder)
            .Select(r => new
            {
                r.Id,
                Channel = r.Channel.ToString(),
                MaterialSku = r.Material.Sku,
                MaterialName = r.Material.Name,
                r.ReservedQuantity,
                r.PriorityOrder,
                r.CutOffUtc
            })
            .ToListAsync(ct);
    }

    public async Task<object> CreateChannelReservationAsync(CreateChannelReservationRequest req, CancellationToken ct = default)
    {
        var res = new ChannelReservation
        {
            Channel = req.Channel,
            MaterialId = req.MaterialId,
            ReservedQuantity = req.ReservedQuantity,
            PriorityOrder = req.PriorityOrder,
            CutOffUtc = req.CutOffUtc
        };
        db.ChannelReservations.Add(res);
        await db.SaveChangesAsync(ct);
        return new { res.Id, Channel = res.Channel.ToString(), res.ReservedQuantity };
    }

    public async Task<object> GradeReturnAsync(Guid returnOrderId, GradeReturnRequest req, CancellationToken ct = default)
    {
        var rma = await db.ReturnOrders.FirstOrDefaultAsync(r => r.Id == returnOrderId, ct)
            ?? throw new NotFoundDomainException(nameof(ReturnOrder), returnOrderId);

        rma.Grade = req.Grade;
        if (!string.IsNullOrWhiteSpace(req.Notes))
            rma.DispositionNotes = req.Notes;

        await db.SaveChangesAsync(ct);
        return new { rma.Id, rma.RmaNumber, Grade = rma.Grade.ToString() };
    }
}
