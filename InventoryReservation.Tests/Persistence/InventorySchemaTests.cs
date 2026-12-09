using InventoryReservation.Tests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace InventoryReservation.Tests.Persistence;

public sealed class InventorySchemaTests(StockroomFixture database) : IClassFixture<StockroomFixture>
{
    [Fact]
    public async Task Migrate_CreatesInventoryAndIdentitySchemas()
    {
        var configuration = database.App.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>();
        await using var connection = new NpgsqlConnection(configuration["ConnectionStrings:Stockroom"]);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """SELECT to_regclass('inventory."Items"') IS NOT NULL AND to_regclass('identity."AspNetUsers"') IS NOT NULL""",
            connection);
        Assert.Equal(true, await command.ExecuteScalarAsync());
    }
}
