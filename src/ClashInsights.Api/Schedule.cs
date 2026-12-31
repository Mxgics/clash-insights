namespace ClashInsights.Api;
public sealed class Schedule {
 public string Id {get;set;} = "";
 public DateTimeOffset NextEligibleAt {get;set;}
}
public static class WarTiming {
    public static DateTimeOffset Next(string state, string? endTime, DateTimeOffset now, DateTimeOffset normal) {
        if (state is ("inWar" or "preparation") && Parse(endTime) is {} end) {
            if (end > now && end < normal.AddMinutes(-2)) return end.AddMinutes(2);
            if (end <= now && now - end < TimeSpan.FromMinutes(30) && now.AddMinutes(2) < normal)
                return now.AddMinutes(2);
        }
        return normal;
    }

    public static DateTimeOffset? Parse(string? value) =>
        DateTimeOffset.TryParseExact(value, "yyyyMMdd'T'HHmmss.fff'Z'", System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal, out var end) ? end : null;
}
