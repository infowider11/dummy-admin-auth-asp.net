using Microsoft.AspNetCore.Mvc.Rendering;

namespace AdminAuthAsp.Services;

public static class TimeZoneHelper
{
    public static List<SelectListItem> GetTimeZoneList()
    {
        return TimeZoneInfo.GetSystemTimeZones()
            .Select(tz => new SelectListItem
            {
                Value = tz.Id,
                Text = tz.DisplayName
            })
            .ToList();
    }

    public static string FormatDateTime(DateTime utcDateTime, string? timeZoneId, string format = "yyyy-MM-dd HH:mm")
    {
        var utc = DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return utc.ToString(format);
        }

        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            var converted = TimeZoneInfo.ConvertTimeFromUtc(utc, tz);
            return converted.ToString(format);
        }
        catch
        {
            return utc.ToString(format);
        }
    }
}
