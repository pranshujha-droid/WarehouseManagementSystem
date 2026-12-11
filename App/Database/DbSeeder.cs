using Microsoft.EntityFrameworkCore;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;

namespace PharmaWms.Infrastructure.Persistence;

public static class DbSeeder
{
    public static async Task SeedAsync(PharmaWmsDbContext db, IPasswordHasher hasher, CancellationToken ct = default)
    {
        if (!await db.Users.AnyAsync(ct))
        {
            var users = new List<AppUser>
            {
                new()
                {
                    Username = "admin",
                    Email = "admin@pharmawms.local",
                    FullName = "Plant System Administrator",
                    PasswordHash = hasher.Hash("Pharma@2026!"),
                    Role = UserRole.Admin,
                    Department = "IT & CSV"
                },
                new()
                {
                    Username = "qa.officer",
                    Email = "qa@pharmawms.local",
                    FullName = "Dr. Priya Sharma (QA)",
                    PasswordHash = hasher.Hash("Pharma@2026!"),
                    Role = UserRole.QaOfficer,
                    Department = "Quality Assurance"
                },
                new()
                {
                    Username = "qc.analyst",
                    Email = "qc@pharmawms.local",
                    FullName = "Rahul Verma (QC)",
                    PasswordHash = hasher.Hash("Pharma@2026!"),
                    Role = UserRole.QcAnalyst,
                    Department = "Quality Control"
                },
                new()
                {
                    Username = "wh.manager",
                    Email = "manager@pharmawms.local",
                    FullName = "Anita Desai (WH Manager)",
                    PasswordHash = hasher.Hash("Pharma@2026!"),
                    Role = UserRole.WarehouseManager,
                    Department = "Supply Chain"
                },
                new()
                {
                    Username = "operator1",
                    Email = "operator@pharmawms.local",
                    FullName = "Vikram Patel (Operator)",
                    PasswordHash = hasher.Hash("Pharma@2026!"),
                    Role = UserRole.WarehouseOperator,
                    Department = "Warehouse Operations"
                }
            };
            db.Users.AddRange(users);
            await db.SaveChangesAsync(ct);
        }

        if (!await db.StorageZones.AnyAsync(ct))
        {
            var zQuarantine = new StorageZone
            {
                Code = "Z-QRN",
                Name = "Receiving Quarantine Zone",
                ZoneType = ZoneType.ReceivingQuarantine,
                StorageCondition = StorageCondition.ControlledRoom,
                MinTempCelsius = 15m,
                MaxTempCelsius = 25m,
                MaxHumidityPercent = 60m
            };
            var zAmbient = new StorageZone
            {
                Code = "Z-AMB",
                Name = "Approved Controlled Room (20-25°C)",
                ZoneType = ZoneType.ApprovedStorage,
                StorageCondition = StorageCondition.ControlledRoom,
                MinTempCelsius = 20m,
                MaxTempCelsius = 25m,
                MaxHumidityPercent = 60m
            };
            var zCold = new StorageZone
            {
                Code = "Z-CLD",
                Name = "Cold Chain Vault (2-8°C)",
                ZoneType = ZoneType.ColdStorage,
                StorageCondition = StorageCondition.ColdChain,
                MinTempCelsius = 2m,
                MaxTempCelsius = 8m,
                MaxHumidityPercent = 65m
            };
            var zNarcotics = new StorageZone
            {
                Code = "Z-CTR",
                Name = "Controlled Substances Cage",
                ZoneType = ZoneType.ControlledNarcotics,
                StorageCondition = StorageCondition.ControlledRoom,
                MinTempCelsius = 15m,
                MaxTempCelsius = 25m,
                MaxHumidityPercent = 55m
            };

            db.StorageZones.AddRange(zQuarantine, zAmbient, zCold, zNarcotics);

            var binQ1 = new StorageBin { Zone = zQuarantine, BinCode = "QRN-A01-01", Aisle = "A01", Rack = "R01", Level = "L1", MaxCapacityKg = 2000m, CurrentLoadKg = 1000m, Barcode = "BIN-QRN-A01-01", RfidTagId = "E200001722110100" };
            var binA1 = new StorageBin { Zone = zAmbient, BinCode = "AMB-A01-01", Aisle = "A01", Rack = "R01", Level = "L1", MaxCapacityKg = 2500m, CurrentLoadKg = 320m, Barcode = "BIN-AMB-A01-01", RfidTagId = "E200001722110101" };
            var binA2 = new StorageBin { Zone = zAmbient, BinCode = "AMB-A01-02", Aisle = "A01", Rack = "R01", Level = "L2", MaxCapacityKg = 2500m, CurrentLoadKg = 600m, Barcode = "BIN-AMB-A01-02", RfidTagId = "E200001722110102" };
            var binC1 = new StorageBin { Zone = zCold, BinCode = "CLD-B01-01", Aisle = "B01", Rack = "R01", Level = "L1", MaxCapacityKg = 1000m, CurrentLoadKg = 40m, Barcode = "BIN-CLD-B01-01", RfidTagId = "E200001722110201" };
            var binN1 = new StorageBin { Zone = zNarcotics, BinCode = "CTR-C01-01", Aisle = "C01", Rack = "R01", Level = "L1", MaxCapacityKg = 500m, CurrentLoadKg = 0m, Barcode = "BIN-CTR-C01-01", RfidTagId = "E200001722110301" };

            db.StorageBins.AddRange(binQ1, binA1, binA2, binC1, binN1);

            var apiParacetamol = new Material
            {
                Sku = "API-PARA-001",
                Name = "Acetaminophen (Paracetamol) USP",
                GenericName = "Acetaminophen",
                Type = MaterialType.ActivePharmaceuticalIngredient,
                RequiredStorage = StorageCondition.ControlledRoom,
                UnitOfMeasure = "KG",
                MinStockLevel = 100m,
                ReorderPoint = 250m,
                ShelfLifeDays = 1095,
                Barcode = "8901234560011",
                SapMaterialNumber = "MAT-100001"
            };
            var apiInsulin = new Material
            {
                Sku = "API-INSU-002",
                Name = "Recombinant Human Insulin",
                GenericName = "Insulin Human",
                Type = MaterialType.ActivePharmaceuticalIngredient,
                RequiredStorage = StorageCondition.ColdChain,
                UnitOfMeasure = "KG",
                MinStockLevel = 10m,
                ReorderPoint = 25m,
                ShelfLifeDays = 730,
                Barcode = "8901234560028",
                SapMaterialNumber = "MAT-100002"
            };
            var excipMcc = new Material
            {
                Sku = "EXC-MCC-101",
                Name = "Microcrystalline Cellulose PH-102",
                GenericName = "MCC",
                Type = MaterialType.Excipient,
                RequiredStorage = StorageCondition.ControlledRoom,
                UnitOfMeasure = "KG",
                MinStockLevel = 200m,
                ReorderPoint = 500m,
                ShelfLifeDays = 1460,
                Barcode = "8901234560103",
                SapMaterialNumber = "MAT-100101"
            };

            db.Materials.AddRange(apiParacetamol, apiInsulin, excipMcc);

            var now = DateTime.UtcNow;
            db.BatchLots.AddRange(
                new BatchLot
                {
                    BatchNumber = "LOT-PARA-2026-01",
                    SupplierLotNumber = "SUP-99102",
                    Material = apiParacetamol,
                    StorageBin = binA1,
                    InitialQuantity = 500m,
                    AvailableQuantity = 320m,
                    Status = BatchStatus.Approved,
                    ManufacturedDateUtc = now.AddMonths(-6),
                    ExpiryDateUtc = now.AddDays(22), // Expiring soon -> FEFO priority!
                    CoaReference = "COA-2026-001",
                    Barcode = "(01)08901234560011(10)LOT-PARA-2026-01",
                    RfidEpc = "3034257BF400000000000001"
                },
                new BatchLot
                {
                    BatchNumber = "LOT-PARA-2026-02",
                    SupplierLotNumber = "SUP-99450",
                    Material = apiParacetamol,
                    StorageBin = binA2,
                    InitialQuantity = 600m,
                    AvailableQuantity = 600m,
                    Status = BatchStatus.Approved,
                    ManufacturedDateUtc = now.AddMonths(-2),
                    ExpiryDateUtc = now.AddMonths(18),
                    CoaReference = "COA-2026-014",
                    Barcode = "(01)08901234560011(10)LOT-PARA-2026-02",
                    RfidEpc = "3034257BF400000000000002"
                },
                new BatchLot
                {
                    BatchNumber = "LOT-INSU-2026-01",
                    SupplierLotNumber = "BIO-4401",
                    Material = apiInsulin,
                    StorageBin = binC1,
                    InitialQuantity = 40m,
                    AvailableQuantity = 40m,
                    Status = BatchStatus.Approved,
                    ManufacturedDateUtc = now.AddMonths(-1),
                    ExpiryDateUtc = now.AddMonths(11),
                    CoaReference = "COA-2026-019",
                    Barcode = "(01)08901234560028(10)LOT-INSU-2026-01",
                    RfidEpc = "3034257BF400000000000003"
                },
                new BatchLot
                {
                    BatchNumber = "LOT-MCC-2026-Q1",
                    SupplierLotNumber = "EX-7721",
                    Material = excipMcc,
                    StorageBin = binQ1,
                    InitialQuantity = 450m,
                    AvailableQuantity = 450m,
                    Status = BatchStatus.Quarantine,
                    ManufacturedDateUtc = now.AddDays(-10),
                    ExpiryDateUtc = now.AddMonths(36),
                    CoaReference = "COA-PENDING"
                });

            db.TemperatureLogs.AddRange(
                new TemperatureLog { Zone = zAmbient, SensorId = "SENS-AMB-01", TemperatureCelsius = 22.4m, HumidityPercent = 45.2m, IsExcursion = false, RecordedAtUtc = now.AddMinutes(-15) },
                new TemperatureLog { Zone = zCold, SensorId = "SENS-CLD-01", TemperatureCelsius = 4.8m, HumidityPercent = 52.0m, IsExcursion = false, RecordedAtUtc = now.AddMinutes(-10) }
            );

            db.SopDocuments.AddRange(
                new SopDocument
                {
                    Code = "SOP-QA-001",
                    Title = "Quarantine & QA Disposition of Incoming Raw Materials",
                    Category = "QA",
                    Version = "3.0",
                    Content = "All incoming APIs and excipients must be received into Zone Z-QRN with Quarantine status. QA Officer must verify COA, sampling results, and apply 21 CFR Part 11 e-signature before releasing to Approved Storage."
                },
                new SopDocument
                {
                    Code = "SOP-WH-012",
                    Title = "Cold Chain Excursion Management (2-8°C)",
                    Category = "ColdChain",
                    Version = "2.1",
                    Content = "If Cold Storage exceeds 8.0°C or drops below 2.0°C for more than 15 minutes, an Excursion Alert must be raised immediately. Affected batches must be placed OnHold pending QA stability evaluation."
                },
                new SopDocument
                {
                    Code = "SOP-WH-005",
                    Title = "FEFO Dispensing & Material Issue",
                    Category = "Operations",
                    Version = "4.0",
                    Content = "Only Approved, non-expired batches may be allocated to production Batch Manufacturing Records (BMR). Picking must strictly follow First-Expired, First-Out (FEFO) order."
                }
            );

            db.ClientTenants.AddRange(
                new ClientTenant
                {
                    ClientCode = "3PL-CIPLA",
                    Name = "Cipla BioPharma 3PL",
                    AllocationPolicy = AllocationPolicy.Fefo,
                    MinShelfLifeDays = 60,
                    StorageRatePerKgDay = 0.65m,
                    PickRatePerUnit = 1.50m
                },
                new ClientTenant
                {
                    ClientCode = "3PL-SUN",
                    Name = "Sun Pharma Logistics",
                    AllocationPolicy = AllocationPolicy.Fifo,
                    MinShelfLifeDays = 30,
                    StorageRatePerKgDay = 0.45m,
                    PickRatePerUnit = 1.10m
                }
            );

            db.WavePlans.AddRange(
                new WavePlan
                {
                    WaveNumber = "WAVE-DC-001",
                    Channel = SalesChannelType.B2B,
                    SlaPriority = 1,
                    CutOffUtc = now.AddHours(4),
                    Status = WaveStatus.Planned,
                    OrderCount = 6,
                    Notes = "Urgent regional DC pallet wave"
                },
                new WavePlan
                {
                    WaveNumber = "WAVE-BEAT-N1",
                    Channel = SalesChannelType.DistributorRoute,
                    RouteOrBeatCode = "BEAT-NORTH-VAN04",
                    SlaPriority = 1,
                    CutOffUtc = now.AddHours(2),
                    Status = WaveStatus.Planned,
                    OrderCount = 12,
                    Notes = "Morning outlet van departure"
                }
            );

            db.ChannelReservations.AddRange(
                new ChannelReservation
                {
                    Channel = SalesChannelType.B2B,
                    Material = apiParacetamol,
                    ReservedQuantity = 200m,
                    PriorityOrder = 1,
                    CutOffUtc = now.AddHours(6)
                },
                new ChannelReservation
                {
                    Channel = SalesChannelType.D2C,
                    Material = apiParacetamol,
                    ReservedQuantity = 75m,
                    PriorityOrder = 2,
                    CutOffUtc = now.AddHours(3)
                }
            );

            await db.SaveChangesAsync(ct);
        }
    }
}
