using Microsoft.Extensions.DependencyInjection.Extensions;

namespace InventoryReservation.Web.Stock;

public static class StockRegistration
{
    public static IServiceCollection AddStock(this IServiceCollection services)
    {
        services.TryAddScoped<StockService>();
        return services;
    }
}
