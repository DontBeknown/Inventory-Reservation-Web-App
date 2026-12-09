using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace InventoryReservation.Web.Data;

internal static class InventoryModel
{
    internal const string SkuIndex = "IX_Items_Sku";
    internal const int SkuLength = 64;
    internal const int NameLength = 160;
    internal const int ShelfLocationLength = 80;

    internal static void Configure(ModelBuilder builder)
    {
        var items = builder.Entity<Item>();
        items.ToTable("Items", "inventory", table =>
        {
            table.HasCheckConstraint("CK_Items_OnHand", """ "OnHand" >= 0 """);
            table.HasCheckConstraint("CK_Items_ReorderPoint", """ "ReorderPoint" >= 0 """);
            table.HasCheckConstraint("CK_Items_StockRevision", """ "StockRevision" >= 0 """);
        });
        items.Property(item => item.Sku).HasMaxLength(SkuLength);
        items.Property(item => item.Name).HasMaxLength(NameLength);
        items.Property(item => item.ShelfLocation).HasMaxLength(ShelfLocationLength);
        items.HasIndex(item => item.Sku).IsUnique().HasDatabaseName(SkuIndex);

        var reservations = builder.Entity<Reservation>();
        reservations.ToTable("Reservations", "inventory", table =>
        {
            table.HasCheckConstraint("CK_Reservations_Quantity", """ "Quantity" > 0 """);
            table.HasCheckConstraint("CK_Reservations_Status",
                """ "Status" IN ('Open', 'PickedUp', 'Cancelled', 'Released') """);
            table.HasCheckConstraint("CK_Reservations_Closure", """
                ("Status" = 'Open' AND "ClosedAtUtc" IS NULL AND "ClosedByStaffId" IS NULL)
                OR ("Status" <> 'Open' AND "ClosedAtUtc" IS NOT NULL AND "ClosedByStaffId" IS NOT NULL)
                """);
        });
        reservations.Property(reservation => reservation.Status).HasConversion<string>();
        reservations.HasOne<Item>().WithMany(item => item.Reservations)
            .HasForeignKey(reservation => reservation.ItemId).OnDelete(DeleteBehavior.Restrict);
        reservations.HasOne<IdentityUser>().WithMany()
            .HasForeignKey(reservation => reservation.CreatedByStaffId).OnDelete(DeleteBehavior.Restrict);
        reservations.HasOne<IdentityUser>().WithMany()
            .HasForeignKey(reservation => reservation.ClosedByStaffId).OnDelete(DeleteBehavior.Restrict);
        reservations.HasIndex(reservation => new { reservation.ItemId, reservation.Status });

        var movements = builder.Entity<StockMovement>();
        movements.ToTable("StockMovements", "inventory");
        movements.Property(movement => movement.Action).HasConversion<string>();
        movements.HasOne(movement => movement.Item).WithMany()
            .HasForeignKey(movement => movement.ItemId).OnDelete(DeleteBehavior.Restrict);
        movements.HasOne<IdentityUser>().WithMany()
            .HasForeignKey(movement => movement.StaffId).OnDelete(DeleteBehavior.Restrict);
        movements.HasOne<Reservation>().WithMany()
            .HasForeignKey(movement => new { movement.ReservationId, movement.ItemId })
            .HasPrincipalKey(reservation => new { reservation.Id, reservation.ItemId })
            .OnDelete(DeleteBehavior.Restrict);
        movements.HasIndex(movement => new { movement.ItemId, movement.RecordedAtUtc });
        movements.HasIndex(movement => movement.ItemId).IsUnique().HasFilter(""" "Action" = 'OpeningCount' """);

        var operations = builder.Entity<SuccessfulOperation>();
        operations.ToTable("SuccessfulOperations", "inventory");
        operations.Property(operation => operation.Id).ValueGeneratedNever();
        operations.Property(operation => operation.Action).HasConversion<string>();
        operations.Property(operation => operation.SavedInput).HasColumnType("jsonb");
        operations.Property(operation => operation.SavedOutcome).HasColumnType("jsonb");
        operations.HasOne<Item>().WithMany().HasForeignKey(operation => operation.ItemId).OnDelete(DeleteBehavior.Restrict);
        operations.HasOne<IdentityUser>().WithMany()
            .HasForeignKey(operation => operation.StaffId).OnDelete(DeleteBehavior.Restrict);
    }
}
