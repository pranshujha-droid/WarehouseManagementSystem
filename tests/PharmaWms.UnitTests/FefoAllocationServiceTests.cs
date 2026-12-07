using FluentAssertions;
using PharmaWms.Application.Common.Exceptions;
using PharmaWms.Application.Services;
using PharmaWms.Domain.Entities;
using PharmaWms.Domain.Enums;
using Xunit;

namespace PharmaWms.UnitTests;

public sealed class FefoAllocationServiceTests
{
    private readonly FefoAllocationService _sut = new();

    [Fact]
    public void Allocate_SelectsEarliestExpiringApprovedBatchesFirst()
    {
        var now = DateTime.UtcNow;
        var batches = new List<BatchLot>
        {
            new() { BatchNumber = "LOT-LATE", Status = BatchStatus.Approved, AvailableQuantity = 100, ExpiryDateUtc = now.AddDays(180) },
            new() { BatchNumber = "LOT-QUARANTINE", Status = BatchStatus.Quarantine, AvailableQuantity = 500, ExpiryDateUtc = now.AddDays(5) },
            new() { BatchNumber = "LOT-EXPIRED", Status = BatchStatus.Approved, AvailableQuantity = 500, ExpiryDateUtc = now.AddDays(-1) },
            new() { BatchNumber = "LOT-SOON", Status = BatchStatus.Approved, AvailableQuantity = 40, ExpiryDateUtc = now.AddDays(15) }
        };

        var result = _sut.Allocate(batches, 70, now);

        result.Should().HaveCount(2);
        result[0].BatchNumber.Should().Be("LOT-SOON");
        result[0].AllocatedQuantity.Should().Be(40);
        result[1].BatchNumber.Should().Be("LOT-LATE");
        result[1].AllocatedQuantity.Should().Be(30);
    }

    [Fact]
    public void Allocate_ThrowsWhenApprovedNonExpiredStockIsInsufficient()
    {
        var now = DateTime.UtcNow;
        var batches = new List<BatchLot>
        {
            new() { BatchNumber = "LOT-ONHOLD", Status = BatchStatus.OnHold, AvailableQuantity = 200, ExpiryDateUtc = now.AddDays(60) },
            new() { BatchNumber = "LOT-OK", Status = BatchStatus.Approved, AvailableQuantity = 25, ExpiryDateUtc = now.AddDays(60) }
        };

        var act = () => _sut.Allocate(batches, 50, now);

        act.Should().Throw<DomainException>()
            .Where(e => e.Code == "INSUFFICIENT_FEFO_STOCK");
    }
}
