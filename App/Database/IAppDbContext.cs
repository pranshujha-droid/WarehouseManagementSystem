using Microsoft.EntityFrameworkCore;
using PharmaWms.Domain.Entities;

namespace PharmaWms.Application.Common.Interfaces;

public interface IAppDbContext
{
    DbSet<AppUser> Users { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<ESignatureRecord> ESignatures { get; }
    DbSet<Material> Materials { get; }
    DbSet<StorageZone> StorageZones { get; }
    DbSet<StorageBin> StorageBins { get; }
    DbSet<GoodsReceiptNote> GoodsReceiptNotes { get; }
    DbSet<GoodsReceiptLine> GoodsReceiptLines { get; }
    DbSet<BatchLot> BatchLots { get; }
    DbSet<InventoryMovement> InventoryMovements { get; }
    DbSet<PickOrder> PickOrders { get; }
    DbSet<PickOrderLine> PickOrderLines { get; }
    DbSet<TemperatureLog> TemperatureLogs { get; }
    DbSet<ExcursionAlert> ExcursionAlerts { get; }
    DbSet<SopDocument> SopDocuments { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<ScanEvent> ScanEvents { get; }
    DbSet<Shipment> Shipments { get; }
    DbSet<ShipmentLine> ShipmentLines { get; }
    DbSet<ReturnOrder> ReturnOrders { get; }
    DbSet<ReturnOrderLine> ReturnOrderLines { get; }
    DbSet<SapSyncLog> SapSyncLogs { get; }
    DbSet<ClientTenant> ClientTenants { get; }
    DbSet<ClientActivityCharge> ClientActivityCharges { get; }
    DbSet<WavePlan> WavePlans { get; }
    DbSet<ChannelReservation> ChannelReservations { get; }
    DbSet<ReplenishmentTask> ReplenishmentTasks { get; }
    DbSet<SerializedUnit> SerializedUnits { get; }
    DbSet<BatchRecall> BatchRecalls { get; }
    DbSet<ControlledSubstanceLog> ControlledSubstanceLogs { get; }
    DbSet<VaccineKitBundle> VaccineKitBundles { get; }
    DbSet<DeviationCapa> DeviationCapas { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface ICurrentUserService
{
    string UserId { get; }
    string Username { get; }
    string Role { get; }
    bool IsAuthenticated { get; }
    string? IpAddress { get; }
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string passwordHash);
}

public interface IJwtTokenService
{
    (string AccessToken, DateTime ExpiresAtUtc) GenerateAccessToken(AppUser user);
    string GenerateRefreshToken();
}
