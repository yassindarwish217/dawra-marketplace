namespace Marketplace;

// Dawra runs in Cairo. Dates shown or checked by the web server use Cairo time, the same clock
// the database uses (docker-compose.yml sets TZ=Africa/Cairo for both containers).
public static class Clock
{
    private static readonly TimeZoneInfo Cairo = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");

    public static DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Cairo);
    public static DateOnly Today => DateOnly.FromDateTime(Now);
}
