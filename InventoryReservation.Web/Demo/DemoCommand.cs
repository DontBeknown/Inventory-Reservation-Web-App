namespace InventoryReservation.Web.Demo;

internal static class DemoCommand
{
    internal static async Task<int> RunAsync(WebApplication app)
    {
        if (!app.Environment.IsDevelopment() ||
            !DemoSetup.IsLocalDemoDatabase(app.Configuration.GetConnectionString("Stockroom")))
        {
            Console.Error.WriteLine("Demo setup requires Development and the local stockroom_demo database. See docs/DEVELOPMENT.md.");
            return 1;
        }

        await using var scope = app.Services.CreateAsyncScope();
        await DemoSetup.SeedAsync(scope.ServiceProvider);
        Console.WriteLine($"Demo data is ready. Sign in as {DemoSetup.Email} using the password in docs/DEVELOPMENT.md.");
        return 0;
    }
}
