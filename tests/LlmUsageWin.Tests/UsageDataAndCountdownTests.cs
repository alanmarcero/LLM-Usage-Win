using LlmUsageWin.Models;

namespace LlmUsageWin.Tests;

public sealed class UsageDataAndCountdownTests
{
    private static DateTime TestDate(int hour, int minute) => new(2025, 1, 2, hour, minute, 0, DateTimeKind.Local);

    [Fact]
    public void UsageData_DisplayAndWeeklyBlockingRules()
    {
        var data = new UsageData();
        Assert.Equal("--", data.DisplayPercentage);

        data.WeeklyPercentage = 78;
        Assert.Equal("--", data.DisplayPercentage);
        Assert.False(data.HasDailyLimit);

        data.Percentage = 20;
        Assert.Equal("20%", data.DisplayPercentage);
        Assert.True(data.HasDailyLimit);

        data.WeeklyPercentage = 100;
        Assert.True(data.IsWeeklyLimitReached);
        Assert.Equal(100, data.DailyPercentage);
        Assert.Equal("100%", data.DisplayPercentage);
        Assert.True(data.IsPrimarySessionUnavailable(UsageProvider.Claude));
        Assert.False(data.IsPrimarySessionUnavailable(UsageProvider.Cursor));

        data.WeeklyBlocksPrimary = false;
        Assert.Equal(20, data.DailyPercentage);
    }

    [Fact]
    public void UsageData_GeminiClaudeGptWeeklyResolvesAcrossSlots()
    {
        var primary = new UsageData
        {
            SonnetWeeklyPercentage = 100,
            SonnetWeeklyLabel = "Weekly (Opus / Sonnet)"
        };
        Assert.Equal(100, primary.GeminiClaudeGptWeeklyPercentage);
        Assert.True(primary.IsDesignSessionUnavailable);

        var secondary = new UsageData
        {
            SonnetWeeklyPercentage = 45,
            SonnetWeeklyLabel = "Weekly (Argon)",
            DesignWeeklyPercentage = 80,
            DesignWeeklyLabel = "Weekly (Claude & GPT)"
        };
        Assert.Equal(80, secondary.GeminiClaudeGptWeeklyPercentage);
        Assert.Equal(45, secondary.GeminiExtraScopedWeeklyPercentage);
        Assert.False(secondary.IsDesignSessionUnavailable);
    }

    [Fact]
    public void UsageCache_RoundTripsIsolatesAndClears()
    {
        var store = new InMemorySettingsStore();
        var snap = new UsageSnapshot
        {
            Percentage = 42,
            ResetTime = "6h 12m",
            WeeklyPercentage = 80,
            OnDemandUsedDollars = 12.34
        };

        UsageCache.Save(snap, "claude", store);
        Assert.Equal(snap, UsageCache.Load("claude", store));
        Assert.Null(UsageCache.Load("codex", store));

        UsageCache.Clear("claude", store);
        Assert.Null(UsageCache.Load("claude", store));
    }

    [Fact]
    public void RelativeTime_Tooltip_Credits_AndOnDemandFormatting()
    {
        var now = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        Assert.Equal("just now", RelativeTime.Format(now.AddSeconds(-3), now));
        Assert.Equal("30s ago", RelativeTime.Format(now.AddSeconds(-30), now));
        Assert.Equal("2m ago", RelativeTime.Format(now.AddMinutes(-2), now));
        Assert.Equal("2h ago", RelativeTime.Format(now.AddHours(-2), now));
        Assert.Equal("2d ago", RelativeTime.Format(now.AddDays(-2), now));
        Assert.False(RelativeTime.IsStale(now.AddSeconds(-240), now));
        Assert.True(RelativeTime.IsStale(now.AddSeconds(-241), now));

        Assert.Equal("Claude: 47% daily, 82% weekly", UsageTooltip.Line("Claude", 47, 82));
        Assert.Equal("Codex: no data yet", UsageTooltip.Line("Codex", null, null));

        Assert.Equal("534 of 5,000 monthly credits used", CreditUsage.Summary(533.5049, 5000));
        Assert.Equal("≈ $21.34 spent at $0.04 per credit", CreditUsage.EstimatedSpend(533.5049));
        Assert.Equal(11, CreditUsage.Percentage(533.5, 5000));
        Assert.Null(CreditUsage.Percentage(10, 0));

        Assert.Equal("$10,000.00", OnDemandUsage.Format(10000));
        Assert.Equal("$12.34", OnDemandUsage.Format(12.34));
        Assert.Equal("$0.00", OnDemandUsage.Format(0));
    }

    [Fact]
    public void DailyCountdownCalculator_DeterministicCases()
    {
        Assert.Null(DailyCountdownCalculator.Calculate(null));
        Assert.Equal("7hr 55min", DailyCountdownCalculator.Calculate("Resets 9:55 PM", TestDate(14, 0)));
        Assert.Equal("23hr 55min", DailyCountdownCalculator.Calculate("Resets 9:55 PM", TestDate(22, 0)));
        Assert.Equal("10hr", DailyCountdownCalculator.Calculate("Resets 12:00 AM", TestDate(14, 0)));
        Assert.Equal("2 hr 40 min", DailyCountdownCalculator.Calculate("Resets in 2 hr 40 min", TestDate(14, 0)));
        Assert.Equal("5 days", DailyCountdownCalculator.Calculate("Resets 5 days", TestDate(14, 0)));
        Assert.Equal("31d 7hr 55min", DailyCountdownCalculator.Calculate("Resets Feb 2, 2025 9:55 PM", TestDate(14, 0)));
        Assert.Equal("23hr 59min", DailyCountdownCalculator.Calculate("Resets 9:55 PM", TestDate(21, 56)));
    }

    [Fact]
    public void WeeklyCountdownCalculator_DeterministicCases()
    {
        Assert.Equal(1, WeeklyCountdownCalculator.ExtractWeekday("Sun 10:00 AM"));
        Assert.Equal(5, WeeklyCountdownCalculator.ExtractWeekday("Thu 10:00 AM"));
        Assert.Equal(7, WeeklyCountdownCalculator.ExtractWeekday("Sat 10:00 AM"));
        Assert.Null(WeeklyCountdownCalculator.ExtractWeekday("Invalid"));

        Assert.Equal((10, 30), WeeklyCountdownCalculator.ExtractTime("Thu 10:30 AM"));
        Assert.Equal((15, 45), WeeklyCountdownCalculator.ExtractTime("Thu 3:45 PM"));
        Assert.Equal((0, 0), WeeklyCountdownCalculator.ExtractTime("Thu 12:00 AM"));
        Assert.Equal((12, 0), WeeklyCountdownCalculator.ExtractTime("Thu 12:00 PM"));

        var aug24 = new DateTime(2026, 8, 24, 11, 43, 0, DateTimeKind.Local);
        Assert.Equal("6d 21hr 18min", WeeklyCountdownCalculator.Calculate("Resets Aug 31, 2026 9:01 AM", aug24));
        Assert.Equal("21hr 18min", WeeklyCountdownCalculator.Calculate("Resets August 25, 2026 at 9:01 AM", aug24));
        Assert.Equal("< 1min", WeeklyCountdownCalculator.FormatCountdown(TestDate(10, 0), TestDate(10, 0).AddSeconds(30)));
        Assert.Equal("1d 2hr", WeeklyCountdownCalculator.Calculate("Fri 11:00 AM", TestDate(9, 0)));
    }
}
