namespace Neotoma.Api.Rentals;

/// <summary>Units of a product that a rental takes, on every day from Start to End.</summary>
public readonly record struct Occupation(DateOnly Start, DateOnly End, int Quantity);

/// <summary>What the customer gets back, or still owes, when the equipment returns.</summary>
public readonly record struct Settlement(int DaysLate, decimal LateFee, decimal DamageCharge, decimal Refund, decimal BalanceDue);

/// <summary>The rules of the business, with no database and no clock.</summary>
public static class RentalMath
{
    /// <summary>Both the first and the last day are charged.</summary>
    public static int Days(DateOnly start, DateOnly end) => end.DayNumber - start.DayNumber + 1;

    public static decimal Total(DateOnly start, DateOnly end, IEnumerable<RentalLine> lines) =>
        Days(start, end) * DailyRate(lines);

    public static decimal Deposit(IEnumerable<RentalLine> lines) => lines.Sum(line => line.DepositPerUnit * line.Quantity);

    /// <summary>
    /// Units free during the whole range: the stock minus the busiest day.
    /// Adding up every overlapping rental would be wrong, because two that never meet can share the same unit.
    /// </summary>
    public static int Available(int stock, DateOnly start, DateOnly end, IEnumerable<Occupation> occupations)
    {
        var overlapping = occupations.Where(o => o.Start <= end && o.End >= start).ToList();

        // Use only goes up when a rental starts, so those days are enough.
        var busiest = overlapping
            .Select(o => o.Start < start ? start : o.Start)
            .Distinct()
            .Select(day => overlapping.Where(o => o.Start <= day && o.End >= day).Sum(o => o.Quantity))
            .DefaultIfEmpty(0)
            .Max();

        return Math.Max(0, stock - busiest);
    }

    /// <summary>Late days cost the same as rented days. The deposit covers what it can and the rest is owed.</summary>
    public static Settlement Settle(DateOnly end, DateOnly returnedOn, IReadOnlyCollection<RentalLine> lines, decimal damageCharge)
    {
        var daysLate = Math.Max(0, returnedOn.DayNumber - end.DayNumber);
        var lateFee = daysLate * DailyRate(lines);
        var rest = Deposit(lines) - lateFee - damageCharge;

        return new Settlement(daysLate, lateFee, damageCharge, Math.Max(0, rest), Math.Max(0, -rest));
    }

    private static decimal DailyRate(IEnumerable<RentalLine> lines) => lines.Sum(line => line.DailyRate * line.Quantity);
}
