using InventoryReservation.Web.Data;
using InventoryReservation.Web.Reservations;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace InventoryReservation.Tests;

public class ReservationServiceTests
{
    [Fact]
    public async Task SaveOnlytheAcceptedReservation()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = CreateOptions(connection);

        await using (var db = new InventoryDbContext(options))
        {
            await db.Database.MigrateAsync();
            var service = new ReservationService(db);

            Assert.Null(await service.ReserveAsync(3));
            Assert.Equal("Only 2 units are available.", await service.ReserveAsync(3));
        }

        await using var check = new InventoryDbContext(options);
        Assert.Equal(2, (await check.InventoryItems.SingleAsync()).AvailableQuantity);
        Assert.Equal(3, (await check.Reservations.SingleAsync()).Quantity);
    }

    [Fact]
    public async Task StaleRequestCannotReserveTheLastUnitTwice()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = CreateOptions(connection);

        await using var winner = new InventoryDbContext(options);
        await winner.Database.MigrateAsync();

        // Start this exercise with one available unit.
        var item = await winner.InventoryItems.SingleAsync();
        item.AvailableQuantity = 1;
        await winner.SaveChangesAsync();

        await using var stale = new InventoryDbContext(options);
        Assert.Equal(1, (await stale.InventoryItems.SingleAsync()).AvailableQuantity);

        Assert.Null(await new ReservationService(winner).ReserveAsync(1));
        Assert.Equal("Stock changed. Check the available quantity and try again.",
            await new ReservationService(stale).ReserveAsync(1));

        await using var check = new InventoryDbContext(options);
        Assert.Equal(0, (await check.InventoryItems.SingleAsync()).AvailableQuantity);
        Assert.Equal(1, (await check.Reservations.SingleAsync()).Quantity);
    }

    private static DbContextOptions<InventoryDbContext> CreateOptions(
        SqliteConnection connection)
    {
        return new DbContextOptionsBuilder<InventoryDbContext>()
            .UseSqlite(connection)
            .Options;
    }
}
