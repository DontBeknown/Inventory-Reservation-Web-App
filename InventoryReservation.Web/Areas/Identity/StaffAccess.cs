using InventoryReservation.Web.Data;
using Microsoft.AspNetCore.Identity;

namespace InventoryReservation.Web.Areas.Identity;

public static class StaffAccess
{
    public const string Policy = "StockroomStaff";

    public static async Task<IdentityResult> ProvisionAsync(
        IServiceProvider services, string email, string password, CancellationToken cancellationToken = default)
    {
        var db = services.GetRequiredService<StockroomDbContext>();
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        var users = services.GetRequiredService<UserManager<IdentityUser>>();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (!await roles.RoleExistsAsync(Policy))
        {
            var roleResult = await roles.CreateAsync(new IdentityRole(Policy));
            if (!roleResult.Succeeded)
                return roleResult;
        }

        var user = new IdentityUser { UserName = email.Trim(), Email = email.Trim() };
        var result = await users.CreateAsync(user, password);
        if (!result.Succeeded)
            return result;

        result = await users.AddToRoleAsync(user, Policy);
        if (result.Succeeded)
            await transaction.CommitAsync(cancellationToken);

        return result;
    }
}
