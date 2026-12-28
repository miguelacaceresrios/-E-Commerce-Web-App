using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Neotoma.Api.Rentals;

[ApiController]
[Authorize]
[Route("api/rentals")]
public class RentalsController(RentalService rentals, BusinessCalendar calendar) : ControllerBase
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    /// <summary>Null lets an administrator see every rental; a customer only sees their own.</summary>
    private string? Owner => User.IsInRole("Admin") ? null : UserId;

    [AllowAnonymous]
    [HttpGet("availability")]
    public async Task<IActionResult> Availability(int productId, DateOnly start, DateOnly end)
    {
        if (end < start) return Problem("The last day is before the first one.", statusCode: 400);

        return await rentals.AvailableAsync(productId, start, end) is { } available
            ? Ok(new { productId, start, end, available })
            : NotFound();
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateRentalRequest request)
    {
        var result = await rentals.CreateAsync(request, UserId, User.FindFirstValue(ClaimTypes.Email)!);
        return result.Rental is { } rental
            ? CreatedAtAction(nameof(Get), new { id = rental.Id }, RentalResponse.From(rental, calendar.Today))
            : Rejected(result);
    }

    /// <summary>A customer's own rentals. For an administrator, all of them.</summary>
    [HttpGet]
    public async Task<IActionResult> List(RentalStatus? status, bool overdue = false) =>
        Ok((await rentals.ListAsync(Owner, status, overdue)).Select(rental => RentalResponse.From(rental, calendar.Today)));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id) =>
        await rentals.FindAsync(id, Owner) is { } rental ? Ok(RentalResponse.From(rental, calendar.Today)) : NotFound();

    [HttpPost("{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id) => Answer(await rentals.CancelAsync(id, Owner));

    [Authorize(Roles = "Admin")]
    [HttpPost("{id:int}/pickup")]
    public async Task<IActionResult> PickUp(int id) => Answer(await rentals.PickUpAsync(id));

    [Authorize(Roles = "Admin")]
    [HttpPost("{id:int}/return")]
    public async Task<IActionResult> Return(int id, ReturnRentalRequest request) => Answer(await rentals.ReturnAsync(id, request));

    private IActionResult Answer(RentalResult result) =>
        result.Rental is { } rental ? Ok(RentalResponse.From(rental, calendar.Today)) : Rejected(result);

    private ObjectResult Rejected(RentalResult result) => Problem(result.Detail, statusCode: result.Error switch
    {
        RentalError.NotFound => 404,
        RentalError.InvalidDates or RentalError.UnknownProduct => 400,
        _ => 409
    });
}
