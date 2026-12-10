using FluentAssertions;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Application.Services;
using PharmaWms.Application.Services.Putaway;
using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;
using Xunit;

namespace PharmaWms.UnitTests;

public sealed class WarehouseFeaturesTests
{
    [Fact]
    public void SmartPutaway_ColdChainBatch_RecommendsColdZoneBinFirst()
    {
        ISmartPutawayService service = new SmartPutawayService(
        [
            new ZoneTypeMatchRule(),
            new StorageConditionMatchRule(),
            new SkuConsolidationRule(),
            new BinUtilizationRule()
        ]);

        var coldZone = new StorageZone { Id = Guid.NewGuid(), Code = "Z-CLD", Name = "Cold Vault", ZoneType = ZoneType.ColdStorage, StorageCondition = StorageCondition.ColdChain };
        var ambZone = new StorageZone { Id = Guid.NewGuid(), Code = "Z-AMB", Name = "Ambient", ZoneType = ZoneType.ApprovedStorage, StorageCondition = StorageCondition.ControlledRoom };

        var coldBin = new StorageBin { Id = Guid.NewGuid(), BinCode = "CLD-01", Zone = coldZone, MaxCapacityKg = 1000m, CurrentLoadKg = 100m };
        var ambBin = new StorageBin { Id = Guid.NewGuid(), BinCode = "AMB-01", Zone = ambZone, MaxCapacityKg = 1000m, CurrentLoadKg = 100m };

        var material = new Material { Id = Guid.NewGuid(), Sku = "API-INSU", RequiredStorage = StorageCondition.ColdChain };
        var batch = new BatchLot { Id = Guid.NewGuid(), BatchNumber = "LOT-1", Material = material, MaterialId = material.Id, Status = BatchStatus.Approved, AvailableQuantity = 50m };

        var recs = service.RecommendBins(batch, [ambBin, coldBin]);

        recs.Should().NotBeEmpty();
        recs[0].BinCode.Should().Be("CLD-01");
    }

    [Fact]
    public void BarcodeParser_Gs1128_ExtractsGtinAndBatchNumber()
    {
        IBarcodeRfidParser parser = new Gs1BarcodeRfidParser();
        var parsed = parser.Parse("(01)08901234560011(10)LOT-PARA-2026-01");

        parsed.ExtractedGtin.Should().Be("08901234560011");
        parsed.ExtractedBatchNumber.Should().Be("LOT-PARA-2026-01");
        parsed.NormalizedLookup.Should().Be("LOT-PARA-2026-01");
    }
}
