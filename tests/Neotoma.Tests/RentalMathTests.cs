using Neotoma.Api.Rentals;

namespace Neotoma.Tests;

public class RentalMathTests
{
    private static DateOnly Day(int day) => new(2027, 1, day);

    private static RentalLine Line(int quantity, decimal rate, decimal deposit) =>
        new() { ProductName = "Taladro", Quantity = quantity, DailyRate = rate, DepositPerUnit = deposit };

    [Fact]
    public void Both_first_and_last_day_are_charged()
    {
        RentalMath.Days(Day(5), Day(5)).Should().Be(1);
        RentalMath.Total(Day(5), Day(7), [Line(2, 10_000, 0), Line(1, 5_000, 0)]).Should().Be(75_000);
    }

    [Fact]
    public void Two_rentals_that_never_meet_share_the_same_unit()
    {
        // One from the 1st to the 3rd and another from the 4th to the 6th: the busiest day uses one unit, not two.
        Occupation[] taken = [new(Day(1), Day(3), 1), new(Day(4), Day(6), 1)];

        RentalMath.Available(2, Day(1), Day(6), taken).Should().Be(1);
    }

    [Fact]
    public void The_day_of_return_is_still_taken()
    {
        Occupation[] taken = [new(Day(1), Day(3), 1)];

        RentalMath.Available(1, Day(3), Day(5), taken).Should().Be(0);
        RentalMath.Available(1, Day(4), Day(5), taken).Should().Be(1);
    }

    [Fact]
    public void A_rental_that_started_before_the_range_counts()
    {
        RentalMath.Available(3, Day(10), Day(11), [new(Day(1), Day(20), 2)]).Should().Be(1);
    }

    [Fact]
    public void Availability_is_never_negative_when_stock_was_lowered()
    {
        RentalMath.Available(1, Day(1), Day(2), [new(Day(1), Day(2), 3)]).Should().Be(0);
    }

    [Theory]
    [InlineData(7, 0, 0, 0, 100_000, 0)]           // a tiempo: vuelve todo el depósito
    [InlineData(6, 0, 0, 0, 100_000, 0)]           // antes de tiempo: no hay mora negativa
    [InlineData(9, 0, 2, 40_000, 60_000, 0)]       // dos días tarde
    [InlineData(9, 30_000, 2, 40_000, 30_000, 0)]  // tarde y con daños
    [InlineData(9, 90_000, 2, 40_000, 0, 30_000)]  // el depósito no alcanza
    public void Settlement(int returned, int damage, int daysLate, int lateFee, int refund, int due)
    {
        RentalMath.Settle(Day(7), Day(returned), [Line(2, 10_000, 50_000)], damage)
            .Should().Be(new Settlement(daysLate, lateFee, damage, refund, due));
    }
}
