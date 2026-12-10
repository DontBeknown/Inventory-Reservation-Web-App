using InventoryReservation.Web.Stock;

namespace InventoryReservation.Web.Pages.Stock;

public sealed class CountModel(StockService stock) : StockWritePage(stock)
{
    public override bool IsReceipt => false;
}
