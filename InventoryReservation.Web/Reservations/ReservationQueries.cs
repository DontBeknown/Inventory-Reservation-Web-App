using InventoryReservation.Web.Data;
using InventoryReservation.Web.Stock.Contracts;
using Microsoft.EntityFrameworkCore;

namespace InventoryReservation.Web.Reservations;

public sealed class ReservationQueries(StockroomDbContext db)
{
    public Task<ItemStock?> FindItemAsync(int itemId, CancellationToken cancellationToken) =>
        db.Items.AsNoTracking().Where(item => item.Id == itemId)
            .WithBalances().SingleOrDefaultAsync(cancellationToken);

    public Task<ReservationDetails?> FindDetailsAsync(int id, CancellationToken cancellationToken) =>
        (from hold in db.Reservations.AsNoTracking()
         where hold.Id == id
         join item in db.Items.AsNoTracking().WithBalances() on hold.ItemId equals item.Id
         join creator in db.Users on hold.CreatedByStaffId equals creator.Id
         join closer in db.Users on hold.ClosedByStaffId equals closer.Id into closers
         from closer in closers.DefaultIfEmpty()
         select new ReservationDetails(hold, item, creator.UserName ?? creator.Id,
             closer == null ? null : closer.UserName ?? closer.Id)).SingleOrDefaultAsync(cancellationToken);

    public Task<List<ReservationRow>> ListAsync(
        int? itemId, bool closed, string? search, string sort, CancellationToken cancellationToken)
    {
        var rows = from hold in db.Reservations.AsNoTracking()
                   where (closed ? hold.Status != ReservationStatus.Open : hold.Status == ReservationStatus.Open)
                       && (itemId == null || hold.ItemId == itemId)
                   join item in db.Items on hold.ItemId equals item.Id
                   join closer in db.Users on hold.ClosedByStaffId equals closer.Id into closers
                   from closer in closers.DefaultIfEmpty()
                   select new ReservationRow
                   {
                       Id = hold.Id,
                       ItemId = item.Id,
                       ItemName = item.Name,
                       ItemSku = item.Sku,
                       RequesterName = hold.RequesterName,
                       Quantity = hold.Quantity,
                       DeadlineUtc = hold.DeadlineUtc,
                       Status = hold.Status,
                       ClosedAtUtc = hold.ClosedAtUtc,
                       ClosedBy = closer == null ? null : closer.UserName ?? closer.Id
                   };

        if (!string.IsNullOrWhiteSpace(search))
        {
            var value = search.Trim();
            var literal = value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
            var pattern = $"%{literal}%";
            var hasId = int.TryParse(value.TrimStart('#'), out var id);
            rows = rows.Where(row => EF.Functions.ILike(row.RequesterName, pattern, "\\")
                || EF.Functions.ILike(row.ItemName, pattern, "\\")
                || EF.Functions.ILike(row.ItemSku, pattern, "\\")
                || (hasId && row.Id == id));
        }

        var ordered = sort switch
        {
            "id" => rows.OrderBy(row => row.Id),
            "-id" => rows.OrderByDescending(row => row.Id),
            "requester" => rows.OrderBy(row => row.RequesterName),
            "-requester" => rows.OrderByDescending(row => row.RequesterName),
            "item" => rows.OrderBy(row => row.ItemName),
            "-item" => rows.OrderByDescending(row => row.ItemName),
            "quantity" => rows.OrderBy(row => row.Quantity),
            "-quantity" => rows.OrderByDescending(row => row.Quantity),
            "-deadline" => rows.OrderByDescending(row => row.DeadlineUtc),
            "status" => rows.OrderBy(row => row.Status),
            "-status" => rows.OrderByDescending(row => row.Status),
            "closer" => rows.OrderBy(row => row.ClosedBy),
            "-closer" => rows.OrderByDescending(row => row.ClosedBy),
            "closed" => rows.OrderBy(row => row.ClosedAtUtc),
            "-closed" => rows.OrderByDescending(row => row.ClosedAtUtc),
            _ => rows.OrderBy(row => row.DeadlineUtc)
        };
        return ordered.ThenBy(row => row.Id).ToListAsync(cancellationToken);
    }
}
