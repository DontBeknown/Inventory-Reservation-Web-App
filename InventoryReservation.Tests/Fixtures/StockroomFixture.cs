using InventoryReservation.Web.Areas.Identity;
using InventoryReservation.Web.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace InventoryReservation.Tests.Fixtures;

public sealed class StockroomFixture : IAsyncLifetime
{
    public const string StaffEmail = "alex@example.test";
    public const string NonstaffEmail = "reader@example.test";
    public const string Password = "Stockroom-test!42";

    private readonly string database = $"stockroom_test_{Guid.NewGuid():N}";
    private readonly NpgsqlConnectionStringBuilder admin = new(
        Environment.GetEnvironmentVariable("STOCKROOM_TEST_POSTGRES")
        ?? "Host=127.0.0.1;Port=55432;Database=postgres;Username=stockroom_test;Password=stockroom-test-only");
    private bool created;

    public string StaffId { get; private set; } = "";
    public WebApplicationFactory<Program> App { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await ExecuteAdminAsync($"CREATE DATABASE {database}");
        created = true;
        App = NewApp();
        await using var scope = App.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        await services.GetRequiredService<StockroomDbContext>().Database.MigrateAsync();
        var provisioned = await StaffAccess.ProvisionAsync(services, StaffEmail, Password);
        Assert.True(provisioned.Succeeded, string.Join(", ", provisioned.Errors.Select(error => error.Description)));

        var users = services.GetRequiredService<UserManager<IdentityUser>>();
        StaffId = (await users.FindByEmailAsync(StaffEmail))!.Id;
        Assert.True((await users.CreateAsync(new IdentityUser
        {
            UserName = NonstaffEmail,
            Email = NonstaffEmail
        }, Password)).Succeeded);
    }

    public WebApplicationFactory<Program> NewApp(Action<IServiceCollection>? customize = null)
    {
        var target = new NpgsqlConnectionStringBuilder(admin.ConnectionString)
        {
            Database = database,
            Pooling = false
        };

        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Stockroom"] = target.ConnectionString,
                ["Stockroom:TimeZone"] = "Asia/Bangkok"
            }));
            if (customize is not null)
                builder.ConfigureServices(customize);
        });
    }

    public static HttpClient CreateClient(WebApplicationFactory<Program> app) => app.CreateClient(new()
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false
    });

    public async Task DisposeAsync()
    {
        if (App is not null)
            await App.DisposeAsync();
        if (created)
            await ExecuteAdminAsync($"DROP DATABASE {database} WITH (FORCE)");
    }

    private async Task ExecuteAdminAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(admin.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
