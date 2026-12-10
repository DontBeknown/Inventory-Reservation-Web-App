using System.Globalization;
using System.Net;
using InventoryReservation.Tests.Fixtures;
using InventoryReservation.Web.Data;
using InventoryReservation.Web.Demo;
using InventoryReservation.Web.Stock.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InventoryReservation.Tests.Demo;

public sealed class DemoSetupTests(StockroomFixture database) : IClassFixture<StockroomFixture>
{
    [Theory]
    [InlineData("Host=127.0.0.1;Database=stockroom_demo;Username=stockroom_local", true)]
    [InlineData("Host=postgres;Database=stockroom_demo;Username=stockroom_local", true)]
    [InlineData("Host=127.0.0.1;Database=stockroom;Username=stockroom_local", false)]
    [InlineData("Host=remote.example;Database=stockroom_demo;Username=stockroom_local", false)]
    [InlineData("Host=localhost;Port=55432;Database=stockroom_demo;Username=stockroom_local", false)]
    [InlineData("Host=localhost;Database=stockroom_demo;Username=another_account", false)]
    [InlineData("not a connection string", false)]
    public void SeedTarget_RecognizesOnlyTheLocalDemoDatabase(string connection, bool expected) =>
        Assert.Equal(expected, DemoSetup.IsLocalDemoDatabase(connection));

    [Fact]
    public async Task ReviewerWalkthroughAndReseed_PreserveEditsAndClosedReservations()
    {
        await using var first = database.App.Services.CreateAsyncScope();
        var db = first.ServiceProvider.GetRequiredService<StockroomDbContext>();
        Assert.False(await db.Items.AnyAsync());
        await DemoSetup.SeedAsync(first.ServiceProvider);

        var keyboard = await db.Items.SingleAsync(item => item.Sku == "DEMO-KBD");
        var overdue = await db.Reservations.SingleAsync();
        Assert.True(overdue.IsOverdue(DateTimeOffset.UtcNow));
        Assert.Equal(1, keyboard.OnHand);

        using var client = StockroomFixture.CreateClient(database.App);
        using var signIn = await StockroomHttp.PostFormAsync(client, "/Identity/Account/Login", new()
        {
            ["Email"] = "demo@stockroom.example",
            ["Password"] = "Stockroom-demo!42"
        });
        Assert.Equal(HttpStatusCode.Redirect, signIn.StatusCode);
        Assert.Contains("Demo keyboard", await client.GetStringAsync("/Catalog?q=DEMO-KBD"));

        var reservation = await SavedAsync($"/Reservations/Create?itemId={keyboard.Id}", new()
        {
            ["Input.OperationId"] = Guid.NewGuid().ToString(),
            ["Input.RequesterName"] = "Casey Example",
            ["Input.Quantity"] = "1",
            ["Input.Deadline"] = DateTimeOffset.UtcNow.AddDays(1).ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture)
        });
        Assert.Contains("Demo keyboard", await client.GetStringAsync("/LowStock"));
        await SavedAsync(reservation + "&handler=Pickup", []);
        var history = await client.GetStringAsync($"/Stock/History?itemId={keyboard.Id}");
        Assert.Contains("Pickup", history);
        Assert.Contains("-1", history);
        Assert.Contains("Reservation #", history);

        var queue = await client.GetStringAsync("/Reservations");
        Assert.Contains("Morgan Example", queue);
        await SavedAsync($"/Reservations/Details?id={overdue.Id}&handler=Release", []);
        Assert.Contains("Morgan Example", await client.GetStringAsync("/Reservations?view=closed"));
        await SavedAsync($"/Catalog/Edit?id={keyboard.Id}", new()
        {
            ["Input.Sku"] = "REVIEW-KBD",
            ["Input.Name"] = "Reviewer keyboard",
            ["Input.ShelfLocation"] = "A-01",
            ["Input.ReorderPoint"] = "0"
        });

        await using var rerun = database.App.Services.CreateAsyncScope();
        await DemoSetup.SeedAsync(rerun.ServiceProvider);
        var verify = rerun.ServiceProvider.GetRequiredService<StockroomDbContext>();
        Assert.Equal(2, await verify.Items.CountAsync());
        Assert.Equal(3, await verify.StockMovements.CountAsync());
        var edited = await verify.Items.SingleAsync(item => item.Sku == "REVIEW-KBD");
        Assert.Equal("Reviewer keyboard", edited.Name);
        Assert.Equal(0, edited.OnHand);
        Assert.Equal(4, (await verify.Items.SingleAsync(item => item.Sku == "DEMO-HDS")).OnHand);
        Assert.Equal(2, await verify.Reservations.CountAsync());
        Assert.Equal(ReservationStatus.Released, (await verify.Reservations.SingleAsync(hold => hold.Id == overdue.Id)).Status);
        Assert.Equal(1, await verify.Users.CountAsync(user => user.Email == "demo@stockroom.example"));

        Assert.Contains("Reviewer keyboard", await client.GetStringAsync("/Catalog"));

        async Task<string> SavedAsync(string path, Dictionary<string, string> input)
        {
            using var response = await StockroomHttp.PostFormAsync(client, path, input);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            return response.Headers.Location!.OriginalString;
        }
    }
}
