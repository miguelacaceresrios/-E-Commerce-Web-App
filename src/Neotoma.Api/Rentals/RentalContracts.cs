using System.ComponentModel.DataAnnotations;

namespace Neotoma.Api.Rentals;

public sealed record CreateRentalRequest(
    DateOnly Start,
    DateOnly End,
    [Required, MinLength(1), MaxLength(20)] IReadOnlyList<RentalLineRequest> Lines);

public sealed record RentalLineRequest([Range(1, int.MaxValue)] int ProductId, [Range(1, 1000)] int Quantity);

public sealed record ReturnRentalRequest([Range(0, 1_000_000_000)] decimal DamageCharge, [MaxLength(500)] string? Note);

public sealed record RentalLineResponse(int ProductId, string ProductName, int Quantity, decimal DailyRate, decimal DepositPerUnit);

public sealed record RentalResponse(
    int Id, string CustomerEmail, DateOnly Start, DateOnly End, int Days, string Status, bool Overdue,
    decimal Total, decimal Deposit, DateOnly? PickedUpOn, DateOnly? ReturnedOn, Settlement? Settlement,
    string? ReturnNote, IReadOnlyList<RentalLineResponse> Lines)
{
    public static RentalResponse From(Rental rental, DateOnly today) => new(
        rental.Id,
        rental.CustomerEmail,
        rental.Start,
        rental.End,
        RentalMath.Days(rental.Start, rental.End),
        rental.Status.ToString(),
        rental.Status == RentalStatus.PickedUp && rental.End < today,
        RentalMath.Total(rental.Start, rental.End, rental.Lines),
        RentalMath.Deposit(rental.Lines),
        rental.PickedUpOn,
        rental.ReturnedOn,
        rental.ReturnedOn is { } returned ? RentalMath.Settle(rental.End, returned, rental.Lines, rental.DamageCharge) : null,
        rental.ReturnNote,
        [.. rental.Lines.Select(line => new RentalLineResponse(line.ProductId, line.ProductName, line.Quantity, line.DailyRate, line.DepositPerUnit))]);
}

/// <summary>Why a request was rejected. The controller turns it into the HTTP answer.</summary>
public enum RentalError
{
    NotFound,
    InvalidDates,
    UnknownProduct,
    NotAvailable,
    WrongStatus,
    ChangedByOther
}

public sealed record RentalResult(Rental? Rental, RentalError? Error = null, string? Detail = null)
{
    public static RentalResult Fail(RentalError error, string detail) => new(null, error, detail);
}
