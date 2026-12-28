using System.Data;
using Microsoft.EntityFrameworkCore;
using Neotoma.Api.Data;
using Neotoma.Api.Model;

namespace Neotoma.Api.Rentals;

public class RentalService(ProductDbContext context, BusinessCalendar calendar)
{
    private const int MaxDays = 90;

    public async Task<int?> AvailableAsync(int productId, DateOnly start, DateOnly end)
    {
        var stock = await context.Products.Where(p => p.Id == productId).Select(p => (int?)p.Stock).SingleOrDefaultAsync();
        return stock is null ? null : RentalMath.Available(stock.Value, start, end, await OccupationsAsync(productId, start, end));
    }

    public async Task<RentalResult> CreateAsync(CreateRentalRequest request, string customerId, string customerEmail)
    {
        if (ValidateDates(request.Start, request.End) is { } problem)
            return RentalResult.Fail(RentalError.InvalidDates, problem);

        // The same product twice counts as one line. Sorted, so that two orders lock products
        // in the same sequence and never wait for each other in a circle.
        var wanted = request.Lines.GroupBy(line => line.ProductId)
            .Select(group => (ProductId: group.Key, Quantity: group.Sum(line => line.Quantity)))
            .OrderBy(line => line.ProductId)
            .ToList();

        return await context.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            context.ChangeTracker.Clear(); // A retry starts from scratch.
            await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);

            var rental = new Rental
            {
                CustomerId = customerId,
                CustomerEmail = customerEmail,
                Start = request.Start,
                End = request.End,
                Status = RentalStatus.Reserved,
                CreatedAtUtc = calendar.UtcNow
            };

            foreach (var (productId, quantity) in wanted)
            {
                var product = await LockProductAsync(productId);
                if (product is null)
                    return RentalResult.Fail(RentalError.UnknownProduct, $"Product {productId} does not exist.");

                var available = RentalMath.Available(
                    product.Stock, request.Start, request.End, await OccupationsAsync(productId, request.Start, request.End));
                if (available < quantity)
                    return RentalResult.Fail(RentalError.NotAvailable, $"{product.Name}: {available} available on those dates.");

                rental.Lines.Add(new RentalLine
                {
                    ProductId = productId,
                    ProductName = product.Name,
                    Quantity = quantity,
                    DailyRate = product.Price,
                    DepositPerUnit = product.DepositPerUnit
                });
            }

            context.Rentals.Add(rental);
            await context.SaveChangesAsync();
            await transaction.CommitAsync();
            return new RentalResult(rental);
        });
    }

    public Task<List<Rental>> ListAsync(string? customerId, RentalStatus? status, bool overdue)
    {
        var today = calendar.Today;
        return context.Rentals.AsNoTracking().Include(r => r.Lines)
            .Where(r => customerId == null || r.CustomerId == customerId)
            .Where(r => status == null || r.Status == status)
            .Where(r => !overdue || (r.Status == RentalStatus.PickedUp && r.End < today))
            .OrderBy(r => r.Start).ThenBy(r => r.Id)
            .Take(200)
            .ToListAsync();
    }

    public Task<Rental?> FindAsync(int id, string? customerId) =>
        context.Rentals.Include(r => r.Lines)
            .SingleOrDefaultAsync(r => r.Id == id && (customerId == null || r.CustomerId == customerId));

    public Task<RentalResult> PickUpAsync(int id) => ChangeAsync(id, null, RentalStatus.Reserved, rental =>
    {
        var today = calendar.Today;
        if (today < rental.Start) return $"It starts on {rental.Start:yyyy-MM-dd}.";
        if (today > rental.End) return "Its dates have passed. Cancel it and create a new one.";

        rental.Status = RentalStatus.PickedUp;
        rental.PickedUpOn = today;
        return null;
    });

    public Task<RentalResult> ReturnAsync(int id, ReturnRentalRequest request) => ChangeAsync(id, null, RentalStatus.PickedUp, rental =>
    {
        rental.Status = RentalStatus.Returned;
        rental.ReturnedOn = calendar.Today;
        rental.DamageCharge = request.DamageCharge;
        rental.LateFee = RentalMath.Settle(rental.End, calendar.Today, rental.Lines, request.DamageCharge).LateFee;
        rental.ReturnNote = request.Note;
        return null;
    });

    /// <param name="customerId">Null for an administrator, who can cancel any reservation.</param>
    public Task<RentalResult> CancelAsync(int id, string? customerId) => ChangeAsync(id, customerId, RentalStatus.Reserved, rental =>
    {
        rental.Status = RentalStatus.Cancelled;
        return null;
    });

    private async Task<RentalResult> ChangeAsync(int id, string? customerId, RentalStatus from, Func<Rental, string?> change)
    {
        var rental = await FindAsync(id, customerId);
        if (rental is null) return RentalResult.Fail(RentalError.NotFound, "Rental not found.");
        if (rental.Status != from) return RentalResult.Fail(RentalError.WrongStatus, $"The rental is {rental.Status}.");
        if (change(rental) is { } problem) return RentalResult.Fail(RentalError.WrongStatus, problem);

        try
        {
            await context.SaveChangesAsync();
            return new RentalResult(rental);
        }
        catch (DbUpdateConcurrencyException)
        {
            return RentalResult.Fail(RentalError.ChangedByOther, "Someone else has just changed this rental.");
        }
    }

    private string? ValidateDates(DateOnly start, DateOnly end)
    {
        if (start < calendar.Today) return "The rental cannot start in the past.";
        if (end < start) return "The last day is before the first one.";
        if (RentalMath.Days(start, end) > MaxDays) return $"A rental lasts {MaxDays} days at most.";
        return start.DayNumber - calendar.Today.DayNumber > 365 ? "Reservations open one year ahead." : null;
    }

    // UPDLOCK makes other reservations of this product wait here until this one commits,
    // so both cannot count the same free unit.
    private Task<Product?> LockProductAsync(int productId) =>
        context.Products.FromSql($"SELECT * FROM Products WITH (UPDLOCK, ROWLOCK) WHERE Id = {productId}").SingleOrDefaultAsync();

    private async Task<List<Occupation>> OccupationsAsync(int productId, DateOnly start, DateOnly end)
    {
        var today = calendar.Today;
        var rows = await context.RentalLines
            .Where(line => line.ProductId == productId)
            .Join(context.Rentals, line => line.RentalId, rental => rental.Id, (line, rental) => new { line.Quantity, rental.Start, rental.End, rental.Status })
            .Where(r => r.Start <= end
                && ((r.Status == RentalStatus.Reserved && r.End >= start) || r.Status == RentalStatus.PickedUp))
            .ToListAsync();

        // Equipment that is late is still out, whatever its end date says.
        return rows.ConvertAll(r => new Occupation(
            r.Start, r.Status == RentalStatus.PickedUp && r.End < today ? today : r.End, r.Quantity));
    }
}
