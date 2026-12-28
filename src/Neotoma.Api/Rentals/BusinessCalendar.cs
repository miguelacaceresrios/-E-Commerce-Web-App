namespace Neotoma.Api.Rentals;

/// <summary>Today, where the business is. At 8 p.m. in Colombia it is already tomorrow in UTC.</summary>
public class BusinessCalendar(TimeProvider time)
{
    private readonly TimeZoneInfo _zone = TimeZoneInfo.FindSystemTimeZoneById(
        Environment.GetEnvironmentVariable("BUSINESS_TIME_ZONE") is { Length: > 0 } zone ? zone : "America/Bogota");

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), _zone).DateTime);

    public DateTime UtcNow => time.GetUtcNow().UtcDateTime;
}
