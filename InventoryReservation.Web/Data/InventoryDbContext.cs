using Microsoft.EntityFrameworkCore;

namespace InventoryReservation.Web.Data;

public class InventoryDbContext : DbContext
{
    public const int DemoItemId = 1;
    public InventoryDbContext(DbContextOptions<InventoryDbContext> options) : base(options)
    {

    }

    public DbSet<InventoryItem> InventoryItems => Set<InventoryItem>();
    public DbSet<Reservation> Reservations => Set<Reservation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {

        modelBuilder.Entity<InventoryItem>()
            .Property(item => item.AvailableQuantity)
            .IsConcurrencyToken();

        modelBuilder.Entity<InventoryItem>().HasData(
            new InventoryItem
            {
                Id = DemoItemId,
                Name = "Keyboard",
                AvailableQuantity = 5
            }
        );

        modelBuilder.Entity<Reservation>()
            .HasOne<InventoryItem>()
            .WithMany()
            .HasForeignKey(reservation => reservation.InventoryItemId);
    }
}
