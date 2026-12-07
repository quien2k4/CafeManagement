namespace CafeManagement.Core.Utils;

public static class VietnamTimeHelper
{
    private static readonly TimeZoneInfo VietnamTimeZone = ResolveVietnamTimeZone();

    private static TimeZoneInfo ResolveVietnamTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
        }
        catch (TimeZoneNotFoundException)
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");
            }
            catch
            {
                return TimeZoneInfo.CreateCustomTimeZone(
                    "ICT",
                    TimeSpan.FromHours(7),
                    "Vietnam Standard Time",
                    "Vietnam Standard Time");
            }
        }
        catch
        {
            return TimeZoneInfo.CreateCustomTimeZone(
                "ICT",
                TimeSpan.FromHours(7),
                "Vietnam Standard Time",
                "Vietnam Standard Time");
        }
    }

    public static DateTime ToVietnamTime(DateTime dt)
    {
        var utc = dt.Kind == DateTimeKind.Utc
            ? dt
            : dt.Kind == DateTimeKind.Local
                ? dt.ToUniversalTime()
                : DateTime.SpecifyKind(dt, DateTimeKind.Utc);

        return TimeZoneInfo.ConvertTimeFromUtc(utc, VietnamTimeZone);
    }

    public static DateTime NowVietnam() => ToVietnamTime(DateTime.UtcNow);

    public static DateTime TodayVietnam() => NowVietnam().Date;

    public static DateTime ToUtcFromVietnam(DateTime vietnamLocalTime)
    {
        var unspecified = DateTime.SpecifyKind(vietnamLocalTime, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(unspecified, VietnamTimeZone);
    }

    public static (DateTime StartUtc, DateTime EndUtc) GetVietnamDateRangeUtc(DateTime fromVietnamDate, DateTime toVietnamDate)
    {
        var startVn = fromVietnamDate.Date;
        var endVnExclusive = toVietnamDate.Date.AddDays(1);
        return (ToUtcFromVietnam(startVn), ToUtcFromVietnam(endVnExclusive));
    }
}
