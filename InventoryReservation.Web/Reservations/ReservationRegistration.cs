using Microsoft.Extensions.DependencyInjection.Extensions;

namespace InventoryReservation.Web.Reservations;

public static class ReservationRegistration
{
    public static IServiceCollection AddReservations(this IServiceCollection services)
    {
        services.TryAddScoped<ReservationService>();
        services.TryAddScoped<ReservationQueries>();
        return services;
    }
}
