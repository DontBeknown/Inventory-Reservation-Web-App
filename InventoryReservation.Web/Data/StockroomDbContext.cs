using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace InventoryReservation.Web.Data;

public sealed class StockroomDbContext(DbContextOptions<StockroomDbContext> options)
    : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<Item> Items => Set<Item>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<SuccessfulOperation> SuccessfulOperations => Set<SuccessfulOperation>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema("identity");
        InventoryModel.Configure(builder);
    }
}
