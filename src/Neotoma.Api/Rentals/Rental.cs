using System.ComponentModel.DataAnnotations;
using Neotoma.Api.Model;

namespace Neotoma.Api.Rentals;

public enum RentalStatus
{
    /// <summary>Units are set aside; the customer has not collected them.</summary>
    Reserved,

    /// <summary>The customer has the equipment and the business holds the deposit.</summary>
    PickedUp,

    Returned,
    Cancelled
}

/// <summary>
/// One rental with everything the customer takes. Prices are copied when it is created:
/// changing the catalogue later never changes a rental that was already agreed.
/// </summary>
public class Rental
{
    public int Id { get; set; }

    [MaxLength(450)]
    public required string CustomerId { get; set; }

    [MaxLength(256)]
    public required string CustomerEmail { get; set; }

    /// <summary>First day of use.</summary>
    public DateOnly Start { get; set; }

    /// <summary>Last day of use, included. The equipment is due back this day.</summary>
    public DateOnly End { get; set; }

    public RentalStatus Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateOnly? PickedUpOn { get; set; }
    public DateOnly? ReturnedOn { get; set; }

    public decimal LateFee { get; set; }
    public decimal DamageCharge { get; set; }

    [MaxLength(500)]
    public string? ReturnNote { get; set; }

    public List<RentalLine> Lines { get; set; } = [];

    /// <summary>Stops two employees from closing the same rental at once.</summary>
    [Timestamp]
    public byte[] Version { get; set; } = [];
}

public class RentalLine
{
    public int Id { get; set; }
    public int RentalId { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }

    [MaxLength(200)]
    public required string ProductName { get; set; }

    public int Quantity { get; set; }
    public decimal DailyRate { get; set; }
    public decimal DepositPerUnit { get; set; }
}
