namespace SparkClient.Services;

public static class ChinaClock
{
    private static readonly TimeZoneInfo ChinaTimeZone = FindChinaTimeZone();

    public static DateTimeOffset Now => TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, ChinaTimeZone);
    public static string Today() => Now.ToString("yyyy-MM-dd");

    private static TimeZoneInfo FindChinaTimeZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"); }
        catch { }
        try { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Shanghai"); }
        catch { return TimeZoneInfo.Local; }
    }
}
