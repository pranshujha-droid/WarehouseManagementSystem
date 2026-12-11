using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Pgvector;
using PharmaWms.Application.Common.Exceptions;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Domain.Entities;

namespace PharmaWms.Infrastructure.Persistence;

public class PharmaWmsDbContext : DbContext, IAppDbContext
{
    public PharmaWmsDbContext(DbContextOptions<PharmaWmsDbContext> options) : base(options)
    {
    }

    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<ESignatureRecord> ESignatures => Set<ESignatureRecord>();
    public DbSet<Material> Materials => Set<Material>();
    public DbSet<StorageZone> StorageZones => Set<StorageZone>();
    public DbSet<StorageBin> StorageBins => Set<StorageBin>();
    public DbSet<GoodsReceiptNote> GoodsReceiptNotes => Set<GoodsReceiptNote>();
    public DbSet<GoodsReceiptLine> GoodsReceiptLines => Set<GoodsReceiptLine>();
    public DbSet<BatchLot> BatchLots => Set<BatchLot>();
    public DbSet<InventoryMovement> InventoryMovements => Set<InventoryMovement>();
    public DbSet<PickOrder> PickOrders => Set<PickOrder>();
    public DbSet<PickOrderLine> PickOrderLines => Set<PickOrderLine>();
    public DbSet<TemperatureLog> TemperatureLogs => Set<TemperatureLog>();
    public DbSet<ExcursionAlert> ExcursionAlerts => Set<ExcursionAlert>();
    public DbSet<SopDocument> SopDocuments => Set<SopDocument>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ScanEvent> ScanEvents => Set<ScanEvent>();
    public DbSet<Shipment> Shipments => Set<Shipment>();
    public DbSet<ShipmentLine> ShipmentLines => Set<ShipmentLine>();
    public DbSet<ReturnOrder> ReturnOrders => Set<ReturnOrder>();
    public DbSet<ReturnOrderLine> ReturnOrderLines => Set<ReturnOrderLine>();
    public DbSet<SapSyncLog> SapSyncLogs => Set<SapSyncLog>();
    public DbSet<ClientTenant> ClientTenants => Set<ClientTenant>();
    public DbSet<ClientActivityCharge> ClientActivityCharges => Set<ClientActivityCharge>();
    public DbSet<WavePlan> WavePlans => Set<WavePlan>();
    public DbSet<ChannelReservation> ChannelReservations => Set<ChannelReservation>();
    public DbSet<ReplenishmentTask> ReplenishmentTasks => Set<ReplenishmentTask>();
    public DbSet<SerializedUnit> SerializedUnits => Set<SerializedUnit>();
    public DbSet<BatchRecall> BatchRecalls => Set<BatchRecall>();
    public DbSet<ControlledSubstanceLog> ControlledSubstanceLogs => Set<ControlledSubstanceLog>();
    public DbSet<VaccineKitBundle> VaccineKitBundles => Set<VaccineKitBundle>();
    public DbSet<DeviationCapa> DeviationCapas => Set<DeviationCapa>();

    public override int SaveChanges()
    {
        EnforceAuditImmutability();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        EnforceAuditImmutability();
        return base.SaveChangesAsync(cancellationToken);
    }

    private void EnforceAuditImmutability()
    {
        var tampered = ChangeTracker.Entries<AuditLog>()
            .Any(e => e.State is EntityState.Modified or EntityState.Deleted);
        if (tampered)
            throw new DomainException("AuditLog is append-only and cannot be modified or deleted (21 CFR Part 11.10(e)).", "AUDIT_IMMUTABLE");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        var isNpgsql = Database.ProviderName?.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) == true;
        if (isNpgsql)
        {
            modelBuilder.HasPostgresExtension("vector");
        }

        modelBuilder.Entity<AppUser>(e =>
        {
            e.HasIndex(x => x.Username).IsUnique();
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.Username).HasMaxLength(64).IsRequired();
            e.Property(x => x.Email).HasMaxLength(150).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(150).IsRequired();
        });

        modelBuilder.Entity<RefreshToken>(e =>
        {
            e.HasIndex(x => x.Token).IsUnique();
            e.HasOne(x => x.User).WithMany(u => u.RefreshTokens).HasForeignKey(x => x.UserId);
        });

        modelBuilder.Entity<ESignatureRecord>(e =>
        {
            e.HasIndex(x => new { x.EntityName, x.EntityId });
            e.HasOne(x => x.User).WithMany(u => u.ESignatures).HasForeignKey(x => x.UserId);
        });

        modelBuilder.Entity<Material>(e =>
        {
            e.HasIndex(x => x.Sku).IsUnique();
            e.Property(x => x.Sku).HasMaxLength(64).IsRequired();
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.MinStockLevel).HasPrecision(18, 4);
            e.Property(x => x.ReorderPoint).HasPrecision(18, 4);
        });

        modelBuilder.Entity<StorageZone>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(32).IsRequired();
            e.Property(x => x.MinTempCelsius).HasPrecision(8, 2);
            e.Property(x => x.MaxTempCelsius).HasPrecision(8, 2);
            e.Property(x => x.MaxHumidityPercent).HasPrecision(8, 2);
        });

        modelBuilder.Entity<StorageBin>(e =>
        {
            e.HasIndex(x => x.BinCode).IsUnique();
            e.Property(x => x.BinCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.MaxCapacityKg).HasPrecision(18, 2);
            e.Property(x => x.CurrentLoadKg).HasPrecision(18, 2);
            e.HasOne(x => x.Zone).WithMany(z => z.Bins).HasForeignKey(x => x.ZoneId);
        });

        modelBuilder.Entity<GoodsReceiptNote>(e =>
        {
            e.HasIndex(x => x.GrnNumber).IsUnique();
            e.Property(x => x.GrnNumber).HasMaxLength(64).IsRequired();
        });

        modelBuilder.Entity<GoodsReceiptLine>(e =>
        {
            e.Property(x => x.ReceivedQuantity).HasPrecision(18, 4);
            e.HasOne(x => x.Grn).WithMany(g => g.Lines).HasForeignKey(x => x.GrnId);
            e.HasOne(x => x.Material).WithMany().HasForeignKey(x => x.MaterialId);
        });

        modelBuilder.Entity<BatchLot>(e =>
        {
            e.HasIndex(x => x.BatchNumber).IsUnique();
            e.HasIndex(x => new { x.MaterialId, x.Status, x.ExpiryDateUtc });
            e.Property(x => x.BatchNumber).HasMaxLength(64).IsRequired();
            e.Property(x => x.InitialQuantity).HasPrecision(18, 4);
            e.Property(x => x.AvailableQuantity).HasPrecision(18, 4).IsConcurrencyToken();
            e.Property(x => x.ReservedQuantity).HasPrecision(18, 4).IsConcurrencyToken();
            e.HasOne(x => x.Material).WithMany(m => m.Batches).HasForeignKey(x => x.MaterialId);
            e.HasOne(x => x.StorageBin).WithMany(b => b.Batches).HasForeignKey(x => x.StorageBinId);
        });

        modelBuilder.Entity<InventoryMovement>(e =>
        {
            e.Property(x => x.Quantity).HasPrecision(18, 4);
            e.HasOne(x => x.BatchLot).WithMany(b => b.Movements).HasForeignKey(x => x.BatchLotId);
        });

        modelBuilder.Entity<PickOrder>(e =>
        {
            e.HasIndex(x => x.OrderNumber).IsUnique();
        });

        modelBuilder.Entity<PickOrderLine>(e =>
        {
            e.Property(x => x.RequestedQuantity).HasPrecision(18, 4);
            e.Property(x => x.PickedQuantity).HasPrecision(18, 4);
            e.HasOne(x => x.PickOrder).WithMany(o => o.Lines).HasForeignKey(x => x.PickOrderId);
            e.HasOne(x => x.Material).WithMany().HasForeignKey(x => x.MaterialId);
            e.HasOne(x => x.AllocatedBatch).WithMany().HasForeignKey(x => x.AllocatedBatchId);
        });

        modelBuilder.Entity<TemperatureLog>(e =>
        {
            e.HasIndex(x => new { x.ZoneId, x.RecordedAtUtc });
            e.Property(x => x.TemperatureCelsius).HasPrecision(8, 2);
            e.Property(x => x.HumidityPercent).HasPrecision(8, 2);
            e.HasOne(x => x.Zone).WithMany(z => z.TemperatureLogs).HasForeignKey(x => x.ZoneId);
        });

        modelBuilder.Entity<ExcursionAlert>(e =>
        {
            e.Property(x => x.RecordedTempCelsius).HasPrecision(8, 2);
            e.HasOne(x => x.Zone).WithMany().HasForeignKey(x => x.ZoneId);
        });

        modelBuilder.Entity<SopDocument>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            if (isNpgsql)
            {
                var vectorConverter = new ValueConverter<float[]?, Vector?>(
                    v => v == null ? null : new Vector(v),
                    v => v == null ? null : v.ToArray());

                e.Property(x => x.Embedding)
                    .HasColumnType("vector(1536)")
                    .HasConversion(vectorConverter);
            }
            else
            {
                e.Ignore(x => x.Embedding);
            }
        });

        modelBuilder.Entity<AuditLog>(e =>
        {
            e.HasIndex(x => x.TimestampUtc);
            e.HasIndex(x => new { x.EntityName, x.EntityId });
        });

        modelBuilder.Entity<ScanEvent>(e =>
        {
            e.HasIndex(x => x.ScannedAtUtc);
            e.HasIndex(x => x.RawCode);
        });

        modelBuilder.Entity<Shipment>(e =>
        {
            e.HasIndex(x => x.ShipmentNumber).IsUnique();
            e.Property(x => x.ShipmentNumber).HasMaxLength(64).IsRequired();
        });

        modelBuilder.Entity<ShipmentLine>(e =>
        {
            e.Property(x => x.Quantity).HasPrecision(18, 4);
            e.HasOne(x => x.Shipment).WithMany(s => s.Lines).HasForeignKey(x => x.ShipmentId);
            e.HasOne(x => x.BatchLot).WithMany().HasForeignKey(x => x.BatchLotId);
        });

        modelBuilder.Entity<ReturnOrder>(e =>
        {
            e.HasIndex(x => x.RmaNumber).IsUnique();
            e.Property(x => x.RmaNumber).HasMaxLength(64).IsRequired();
        });

        modelBuilder.Entity<ReturnOrderLine>(e =>
        {
            e.Property(x => x.Quantity).HasPrecision(18, 4);
            e.HasOne(x => x.ReturnOrder).WithMany(r => r.Lines).HasForeignKey(x => x.ReturnOrderId);
            e.HasOne(x => x.Material).WithMany().HasForeignKey(x => x.MaterialId);
            e.HasOne(x => x.BatchLot).WithMany().HasForeignKey(x => x.BatchLotId);
        });

        modelBuilder.Entity<SapSyncLog>(e =>
        {
            e.HasIndex(x => x.CreatedAtUtc);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.SapDocumentNumber);
        });

        modelBuilder.Entity<Material>(m =>
        {
            m.Property(x => x.UnitsPerCase).HasPrecision(18, 2);
            m.Property(x => x.UnitsPerInnerPack).HasPrecision(18, 2);
        });

        modelBuilder.Entity<BatchLot>(b =>
        {
            b.Property(x => x.Mrp).HasPrecision(18, 2);
            b.HasOne(x => x.ClientTenant).WithMany().HasForeignKey(x => x.ClientTenantId);
        });

        modelBuilder.Entity<ClientTenant>(e =>
        {
            e.HasIndex(x => x.ClientCode).IsUnique();
            e.Property(x => x.StorageRatePerKgDay).HasPrecision(18, 4);
            e.Property(x => x.PickRatePerUnit).HasPrecision(18, 4);
        });

        modelBuilder.Entity<ClientActivityCharge>(e =>
        {
            e.Property(x => x.Quantity).HasPrecision(18, 4);
            e.Property(x => x.UnitRate).HasPrecision(18, 4);
            e.Property(x => x.TotalAmount).HasPrecision(18, 2);
            e.HasOne(x => x.ClientTenant).WithMany(c => c.ActivityCharges).HasForeignKey(x => x.ClientTenantId);
        });

        modelBuilder.Entity<WavePlan>(e =>
        {
            e.HasIndex(x => x.WaveNumber).IsUnique();
        });

        modelBuilder.Entity<ChannelReservation>(e =>
        {
            e.Property(x => x.ReservedQuantity).HasPrecision(18, 4);
            e.HasOne(x => x.Material).WithMany().HasForeignKey(x => x.MaterialId);
        });

        modelBuilder.Entity<ReplenishmentTask>(e =>
        {
            e.HasIndex(x => x.TaskNumber).IsUnique();
            e.Property(x => x.RequestedQuantity).HasPrecision(18, 4);
            e.HasOne(x => x.Material).WithMany().HasForeignKey(x => x.MaterialId);
        });

        modelBuilder.Entity<BatchLot>(b =>
        {
            b.Property(x => x.MaxTorMinutes).HasPrecision(18, 2);
            b.Property(x => x.AccumulatedTorMinutes).HasPrecision(18, 2);
        });

        modelBuilder.Entity<SerializedUnit>(e =>
        {
            e.HasIndex(x => x.Sgtin).IsUnique();
            e.HasOne(x => x.BatchLot).WithMany().HasForeignKey(x => x.BatchLotId);
            e.HasOne(x => x.ParentSerial).WithMany(p => p.Children).HasForeignKey(x => x.ParentSerialId);
        });

        modelBuilder.Entity<BatchRecall>(e =>
        {
            e.HasIndex(x => x.RecallNumber).IsUnique();
            e.Property(x => x.UnitsFrozen).HasPrecision(18, 4);
            e.HasOne(x => x.BatchLot).WithMany().HasForeignKey(x => x.BatchLotId);
        });

        modelBuilder.Entity<ControlledSubstanceLog>(e =>
        {
            e.Property(x => x.Quantity).HasPrecision(18, 4);
            e.HasOne(x => x.BatchLot).WithMany().HasForeignKey(x => x.BatchLotId);
        });

        modelBuilder.Entity<VaccineKitBundle>(e =>
        {
            e.HasIndex(x => x.KitNumber).IsUnique();
            e.HasOne(x => x.VaccineBatch).WithMany().HasForeignKey(x => x.VaccineBatchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.DiluentBatch).WithMany().HasForeignKey(x => x.DiluentBatchId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DeviationCapa>(e =>
        {
            e.HasIndex(x => x.CapaNumber).IsUnique();
            e.HasOne(x => x.BatchLot).WithMany().HasForeignKey(x => x.BatchLotId);
        });
    }
}
