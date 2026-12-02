using InventoryReservation.Web.Reservations;
using Xunit;

namespace InventoryReservation.Tests;

public class ReservationRuleTests
{
    [Theory]
    [InlineData(5, 3, null)]
    [InlineData(2, 2, null)]
    [InlineData(2, 3, "Only 2 units are available.")]
    [InlineData(5, 0, "Please enter a positive number.")]
    [InlineData(5, -1, "Please enter a positive number.")]
    public void ReturnsExpectedError(int available, int requested, string? expected)
    {
        Assert.Equal(expected, ReservationRules.GetError(available, requested));
    }
}
