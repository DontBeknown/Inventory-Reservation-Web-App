using InventoryReservation.Web.Stock;

namespace InventoryReservation.Web.Pages.Stock;

public sealed class ReceiveModel(StockService stock) : StockWritePage(stock)
{
    public override bool IsReceipt => true;
}
