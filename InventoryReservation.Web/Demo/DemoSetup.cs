using InventoryReservation.Web.Areas.Identity;
using InventoryReservation.Web.Data;
using InventoryReservation.Web.Stock.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InventoryReservation.Web.Demo;

public static class DemoSetup
{
    internal const string Email = "demo@stockroom.example";
    internal const string Password = "Stockroom-demo!42";
    private const int KeyboardId = 2_000_000_001;
    private const int HeadsetId = 2_000_000_002;
    private const int OverdueReservationId = 2_000_000_001;

    public static bool IsLocalDemoDatabase(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            return false;

        try
        {
            var target = new NpgsqlConnectionStringBuilder(connectionString);
            return target is
            {
                Host: "127.0.0.1" or "localhost" or "postgres",
                Port: 5432,
                Database: "stockroom_demo",
                Username: "stockroom_local"
            };
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    public static async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        var db = services.GetRequiredService<StockroomDbContext>();
        var users = services.GetRequiredService<UserManager<IdentityUser>>();
        var user = await users.FindByEmailAsync(Email);
        if (user is null)
        {
            var provisioned = await StaffAccess.ProvisionAsync(services, Email, Password, cancellationToken);
            if (!provisioned.Succeeded)
                throw new InvalidOperationException(string.Join(" ", provisioned.Errors.Select(error => error.Description)));

            user = await users.FindByEmailAsync(Email);
        }

        if (user is null || !await users.IsInRoleAsync(user, StaffAccess.Policy))
            throw new InvalidOperationException("The fictional demo account needs the StockroomStaff role.");

        var now = services.GetRequiredService<TimeProvider>().GetUtcNow();
        // Fixed IDs keep seed records identifiable even after stockroom staff change their SKU or status.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await EnsureItemAsync(KeyboardId, "DEMO-KBD", "Demo keyboard", "A-01", 1, 0);
        var headset = await EnsureItemAsync(HeadsetId, "DEMO-HDS", "Demo headset", "B-02", 4, 1);
        if (!await db.Reservations.AnyAsync(reservation => reservation.Id == OverdueReservationId, cancellationToken))
        {
            db.Reservations.Add(new Reservation
            {
                Id = OverdueReservationId,
                ItemId = HeadsetId,
                RequesterName = "Morgan Example",
                Quantity = 2,
                DeadlineUtc = now.AddDays(-1),
                Status = ReservationStatus.Open,
                CreatedByStaffId = user.Id,
                CreatedAtUtc = now.AddDays(-2)
            });
            headset.StockRevision++;
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        async Task<Item> EnsureItemAsync(int id, string sku, string name, string shelf, int onHand, int reorderPoint)
        {
            if (await db.Items.FindAsync([id], cancellationToken) is { } existing)
                return existing;

            var item = new Item
            {
                Id = id, Sku = sku, Name = name, ShelfLocation = shelf,
                OnHand = onHand, ReorderPoint = reorderPoint, StockRevision = 1
            };
            db.StockMovements.Add(new StockMovement
            {
                Item = item,
                Action = StockMovementAction.OpeningCount,
                QuantityChange = onHand,
                StaffId = user.Id,
                RecordedAtUtc = now.AddDays(-2)
            });
            return item;
        }
    }
}
