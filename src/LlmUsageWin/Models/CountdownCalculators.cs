using System.Text.RegularExpressions;

namespace LlmUsageWin.Models;

public static partial class DailyCountdownCalculator
{
    [GeneratedRegex(@"^\s*resets?\s+(in\s+)?", RegexOptions.IgnoreCase)]
    private static partial Regex ResetPrefixRegex();

    public static string? Calculate(string? resetString, DateTime? currentDate = null)
    {
        if (resetString is null) return null;
        var now = currentDate ?? DateTime.Now;

        if (WeeklyCountdownCalculator.ExtractAbsoluteDate(resetString) is not null)
            return WeeklyCountdownCalculator.Calculate(resetString, now);

        var time = WeeklyCountdownCalculator.ExtractTime(resetString);
        if (time is null)
            return StripResetPrefix(resetString);

        var target = NextOccurrence(time.Value.Hour, time.Value.Minute, now);
        return WeeklyCountdownCalculator.FormatCountdown(now, target);
    }

    public static string StripResetPrefix(string input)
    {
        return ResetPrefixRegex().Replace(input, string.Empty).Trim();
    }

    private static DateTime NextOccurrence(int hour, int minute, DateTime currentDate)
    {
        var target = new DateTime(
            currentDate.Year, currentDate.Month, currentDate.Day,
            hour, minute, 0, currentDate.Kind);

        if (target <= currentDate)
            target = target.AddDays(1);

        return target;
    }
}

public static partial class WeeklyCountdownCalculator
{
    private static readonly Dictionary<string, int> DayAbbreviations = new(StringComparer.Ordinal)
    {
        ["Sun"] = 1,
        ["Mon"] = 2,
        ["Tue"] = 3,
        ["Wed"] = 4,
        ["Thu"] = 5,
        ["Fri"] = 6,
        ["Sat"] = 7
    };

    private static readonly Dictionary<string, int> MonthNumbers = new(StringComparer.OrdinalIgnoreCase)
    {
        ["jan"] = 1, ["feb"] = 2, ["mar"] = 3, ["apr"] = 4, ["may"] = 5, ["jun"] = 6,
        ["jul"] = 7, ["aug"] = 8, ["sep"] = 9, ["oct"] = 10, ["nov"] = 11, ["dec"] = 12
    };

    [GeneratedRegex(@"\b(Jan(?:uary)?|Feb(?:ruary)?|Mar(?:ch)?|Apr(?:il)?|May|Jun(?:e)?|Jul(?:y)?|Aug(?:ust)?|Sep(?:tember)?|Oct(?:ober)?|Nov(?:ember)?|Dec(?:ember)?)\s+(\d{1,2}),\s+(\d{4})(?:\s+at)?\s+(\d{1,2}):(\d{2})\s*(AM|PM)\b", RegexOptions.IgnoreCase)]
    private static partial Regex AbsoluteDateRegex();

    [GeneratedRegex(@"(\d{1,2}):(\d{2})\s*(AM|PM)", RegexOptions.IgnoreCase)]
    private static partial Regex TimeRegex();

    public static string? Calculate(string? resetString, DateTime? currentDate = null)
    {
        if (resetString is null) return null;
        var now = currentDate ?? DateTime.Now;

        if (ExtractAbsoluteDate(resetString) is DateTime absTarget)
            return FormatCountdown(now, absTarget);

        var weekday = ExtractWeekday(resetString);
        var time = ExtractTime(resetString);
        if (weekday is null || time is null)
            return DailyCountdownCalculator.StripResetPrefix(resetString);

        var target = CalculateTargetDate(weekday.Value, time.Value.Hour, time.Value.Minute, now);
        return FormatCountdown(now, target);
    }

    public static DateTime? ExtractAbsoluteDate(string input)
    {
        var match = AbsoluteDateRegex().Match(input);
        if (!match.Success) return null;

        var monthKey = match.Groups[1].Value[..3].ToLowerInvariant();
        if (!MonthNumbers.TryGetValue(monthKey, out var month)) return null;
        if (!int.TryParse(match.Groups[2].Value, out var day)) return null;
        if (!int.TryParse(match.Groups[3].Value, out var year)) return null;
        if (!int.TryParse(match.Groups[4].Value, out var hour)) return null;
        if (!int.TryParse(match.Groups[5].Value, out var minute)) return null;

        var ampm = match.Groups[6].Value.ToUpperInvariant();
        if (ampm == "PM" && hour != 12) hour += 12;
        else if (ampm == "AM" && hour == 12) hour = 0;

        try
        {
            return new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Local);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Returns 1 (Sun) through 7 (Sat) matching Apple Calendar weekday numbering.
    /// </summary>
    public static int? ExtractWeekday(string input)
    {
        foreach (var (abbrev, weekday) in DayAbbreviations)
        {
            if (input.Contains(abbrev, StringComparison.Ordinal))
                return weekday;
        }
        return null;
    }

    public static (int Hour, int Minute)? ExtractTime(string input)
    {
        var match = TimeRegex().Match(input);
        if (!match.Success) return null;

        if (!int.TryParse(match.Groups[1].Value, out var hour)) return null;
        if (!int.TryParse(match.Groups[2].Value, out var minute)) return null;
        var ampm = match.Groups[3].Value.ToUpperInvariant();

        if (ampm == "PM" && hour != 12) hour += 12;
        else if (ampm == "AM" && hour == 12) hour = 0;

        return (hour, minute);
    }

    public static DateTime CalculateTargetDate(int weekday, int hour, int minute, DateTime? currentDate = null)
    {
        var now = currentDate ?? DateTime.Now;
        var currentWeekday = (int)now.DayOfWeek + 1; // Sunday=1 .. Saturday=7

        var daysUntilReset = weekday - currentWeekday;
        if (daysUntilReset < 0) daysUntilReset += 7;

        var target = now.Date.AddDays(daysUntilReset).AddHours(hour).AddMinutes(minute);
        target = DateTime.SpecifyKind(target, now.Kind);

        if (target <= now)
            target = target.AddDays(7);

        return target;
    }

    public static string FormatCountdown(DateTime currentDate, DateTime targetDate)
    {
        var diff = targetDate - currentDate;
        if (diff <= TimeSpan.Zero) return "< 1min";

        var parts = new List<string>(3);
        if (diff.Days > 0) parts.Add($"{diff.Days}d");
        if (diff.Hours > 0) parts.Add($"{diff.Hours}hr");
        if (diff.Minutes > 0) parts.Add($"{diff.Minutes}min");

        return parts.Count == 0 ? "< 1min" : string.Join(" ", parts);
    }
}
