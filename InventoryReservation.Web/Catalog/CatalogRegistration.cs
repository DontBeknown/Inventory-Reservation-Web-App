namespace InventoryReservation.Web.Catalog;

public static class CatalogRegistration
{
    public static IServiceCollection AddCatalog(this IServiceCollection services) => services.AddScoped<CatalogService>();
}
