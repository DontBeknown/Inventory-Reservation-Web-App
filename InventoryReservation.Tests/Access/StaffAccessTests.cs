using System.Net;
using InventoryReservation.Tests.Fixtures;

namespace InventoryReservation.Tests.Access;

public sealed class StaffAccessTests(StockroomFixture database) : IClassFixture<StockroomFixture>
{
    [Fact]
    public async Task LandingPage_GuestIsRedirectedToSignIn()
    {
        using var client = StockroomFixture.CreateClient(database.App);
        var response = await client.GetAsync("/");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Identity/Account/Login?", response.Headers.Location?.PathAndQuery);
    }

    [Fact]
    public async Task ProvisionedStaff_CanSignInAfterRestart()
    {
        using var first = StockroomFixture.CreateClient(database.App);
        await StockroomHttp.SignInAsync(first);
        Assert.Equal(HttpStatusCode.OK, (await first.GetAsync("/Catalog")).StatusCode);

        await using var restarted = database.NewApp();
        using var second = StockroomFixture.CreateClient(restarted);
        await StockroomHttp.SignInAsync(second);
        Assert.Equal(HttpStatusCode.OK, (await second.GetAsync("/Catalog")).StatusCode);
    }

    [Fact]
    public async Task ProtectedPost_DeniesGuestAndNonstaff()
    {
        using var client = StockroomFixture.CreateClient(database.App);
        using var guest = await client.PostAsync("/", null);
        Assert.StartsWith("/Identity/Account/Login?", guest.Headers.Location?.PathAndQuery);

        await StockroomHttp.SignInAsync(client, StockroomFixture.NonstaffEmail);
        foreach (var request in new[] { await client.GetAsync("/"), await client.PostAsync("/", null) })
        {
            using var response = request;
            Assert.StartsWith("/Identity/Account/AccessDenied?", response.Headers.Location?.PathAndQuery);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(response.Headers.Location)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/Identity/Account/Register")).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await client.PostAsync("/Identity/Account/Register", null)).StatusCode);
    }

    [Fact]
    public async Task SignOutPost_WithoutAntiforgeryTokenIsRejected()
    {
        using var client = StockroomFixture.CreateClient(database.App);
        await StockroomHttp.SignInAsync(client);
        using var response = await client.PostAsync("/Identity/Account/Logout", null);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Catalog")).StatusCode);
    }
}
