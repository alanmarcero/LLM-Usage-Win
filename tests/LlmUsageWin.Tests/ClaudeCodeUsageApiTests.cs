using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using LlmUsageWin.Models;
using LlmUsageWin.Services;

namespace LlmUsageWin.Tests;

public sealed class ClaudeCodeUsageApiTests
{
    private static readonly TimeZoneInfo Eastern = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");

    private const string UsageBody = """
    {
      "five_hour": {"utilization": 5.0, "resets_at": "2026-10-21T18:10:00.219432+00:00"},
      "limits": [
        {"kind": "session", "percent": 5, "resets_at": "2026-10-21T18:10:00.219432+00:00", "scope": null},
        {"kind": "weekly_all", "percent": 14.4, "resets_at": "2026-10-25T07:00:00.219453+00:00", "scope": null},
        {"kind": "weekly_scoped", "percent": 0, "resets_at": "2026-10-25T07:00:00+00:00",
         "scope": {"model": {"id": null, "display_name": "Fable"}, "surface": null}},
        {"kind": "weekly_scoped", "percent": 30, "resets_at": "2026-10-25T07:00:00+00:00",
         "scope": {"model": {"id": null, "display_name": "Sonnet"}, "surface": null}}
      ]
    }
    """;

    [Fact]
    public void ParseLogin_ReadsTokenExpiryAndPlan()
    {
        var data = Encoding.UTF8.GetBytes("""{"claudeAiOauth":{"accessToken":"fake-token","expiresAt":1792609892000,"subscriptionType":"team"}}""");

        var login = ClaudeCodeUsageApi.ParseLogin(data);

        Assert.Equal(new ClaudeCodeUsageApi.Login(
            "fake-token",
            DateTimeOffset.FromUnixTimeSeconds(1_792_609_892),
            "team"), login);
    }

    [Fact]
    public void ParseLogin_WithoutClaudeAiOauthOrEmptyToken_ReturnsNull()
    {
        Assert.Null(ClaudeCodeUsageApi.ParseLogin(Encoding.UTF8.GetBytes("""{"mcpOAuth":{"server":{"accessToken":"fake"}}}""")));
        Assert.Null(ClaudeCodeUsageApi.ParseLogin(Encoding.UTF8.GetBytes("""{"claudeAiOauth":{"accessToken":""}}""")));
    }

    [Fact]
    public void UsageResult_MapsSessionWeeklyAndScopedLimits_AndDropsHiddenFable()
    {
        var result = ClaudeCodeUsageApi.UsageResult(Encoding.UTF8.GetBytes(UsageBody), 200, "Team", Eastern);

        Assert.True(result.Success);
        Assert.Equal(5, result.Percentage);
        Assert.Equal("Resets Oct 21, 2026 2:10 PM", result.ResetTime);
        Assert.Equal(14, result.WeeklyPercentage);
        Assert.Equal("Resets Oct 25, 2026 3:00 AM", result.WeeklyResetTime);
        Assert.Equal(30, result.SonnetWeeklyPercentage);
        Assert.Equal("Weekly (Sonnet)", result.SonnetWeeklyLabel);
        Assert.Null(result.DesignWeeklyPercentage);
        Assert.Null(result.DesignWeeklyLabel);
        Assert.Equal("Team", result.PlanName);
        Assert.Contains("\"httpStatus\": 200", result.Debug);
        Assert.Contains("weekly_scoped", result.Debug);
    }

    [Fact]
    public void UsageResult_Handles401ServerErrorAndEmptyLimits()
    {
        var unauth = ClaudeCodeUsageApi.UsageResult([], 401, null);
        Assert.False(unauth.Success);
        Assert.Equal(ClaudeCodeUsageApi.ExpiredLoginMessage, unauth.Error);

        var err503 = ClaudeCodeUsageApi.UsageResult(Encoding.UTF8.GetBytes("busy"), 503, null);
        Assert.False(err503.Success);
        Assert.Equal("Claude usage request failed (HTTP 503). Will retry automatically.", err503.Error);

        var empty = ClaudeCodeUsageApi.UsageResult(Encoding.UTF8.GetBytes("""{"limits":[]}"""), 200, null);
        Assert.False(empty.Success);
        Assert.NotNull(empty.Error);
    }

    [Fact]
    public async Task FetchResult_ExpiredLogin_SkipsNetworkRequest()
    {
        var login = new ClaudeCodeUsageApi.Login("fake-token", DateTimeOffset.FromUnixTimeSeconds(100), null);
        var result = await ClaudeCodeUsageApi.FetchResultAsync(login, now: DateTimeOffset.FromUnixTimeSeconds(200));

        Assert.False(result.Success);
        Assert.Equal(ClaudeCodeUsageApi.ExpiredLoginMessage, result.Error);
    }

    [Fact]
    public async Task FetchResult_SendsClaudeCodeUserAgentAndBetaHeader()
    {
        string? sentUa = null;
        string? sentBeta = null;
        using var client = new HttpClient(new MockHttpMessageHandler(req =>
        {
            sentUa = req.Headers.TryGetValues("User-Agent", out var uas) ? string.Join(" ", uas) : null;
            sentBeta = req.Headers.TryGetValues("anthropic-beta", out var betas) ? string.Join(",", betas) : null;
            return MockHttpMessageHandler.Json(HttpStatusCode.OK, UsageBody);
        }));

        var login = new ClaudeCodeUsageApi.Login("fake-token", null, "team");
        var res = await ClaudeCodeUsageApi.FetchResultAsync(login, httpClient: client);

        Assert.True(res.Success);
        Assert.Matches(@"^claude-cli/\d+\.\d+\.\d+ \(external, cli\)$", sentUa ?? "");
        Assert.Equal(ClaudeCodeUsageApi.BetaHeader, sentBeta);
        Assert.Equal("?cedar_ember=1", ClaudeCodeUsageApi.UsageUri.Query);
    }

    [Fact]
    public void ResetText_ConvertsAndRoundsToNearestMinute()
    {
        Assert.Equal("Resets Oct 25, 2026 3:00 AM", ClaudeCodeUsageApi.ResetText("2026-10-25T07:00:00.219453+00:00", Eastern));
        Assert.Equal("Resets Oct 25, 2026 3:00 AM", ClaudeCodeUsageApi.ResetText("2026-10-25T06:59:59.912345+00:00", Eastern));
        Assert.Null(ClaudeCodeUsageApi.ResetText("soon", Eastern));
    }

    [Fact]
    public void UsageResult_ParsesCedarEmberResetsAndExtraUsage()
    {
        var body = """
        {
          "limits": [{"kind": "session", "percent": 5, "resets_at": null, "scope": null}],
          "cedar_ember": {
            "eligible": true,
            "grants": [
              {"id": "g1", "label": "Full reset", "resets_left": 2, "ends_at": "2026-11-12T22:12:00Z"},
              {"id": "g2", "label": "", "resets_left": 1, "ends_at": null},
              {"id": "g3", "label": "Weekly reset", "resets_left": 0, "ends_at": "2026-11-20T22:12:00Z"}
            ]
          },
          "extra_usage": {"is_enabled": false, "monthly_limit": 30000, "used_credits": 30004.0}
        }
        """;

        var result = ClaudeCodeUsageApi.UsageResult(Encoding.UTF8.GetBytes(body), 200, null, Eastern);

        Assert.Equal(3, result.AvailableResets);
        Assert.Equal(
        [
            new UsageReset("Full reset", "Nov 12 at 5:12 PM EST"),
            new UsageReset("Full reset", "Nov 12 at 5:12 PM EST"),
            new UsageReset(null, null)
        ], result.Resets);
        Assert.Equal(300.04, result.ExtraUsageUsed);
        Assert.Equal(300.0, result.ExtraUsageLimit);

        var zeroLimitBody = """
        {"limits": [{"kind": "session", "percent": 5}], "cedar_ember": {"eligible": false}, "extra_usage": {"is_enabled": false, "monthly_limit": 0, "used_credits": 0}}
        """;
        var res2 = ClaudeCodeUsageApi.UsageResult(Encoding.UTF8.GetBytes(zeroLimitBody), 200, null, Eastern);
        Assert.Null(res2.AvailableResets);
        Assert.Null(res2.ExtraUsageUsed);
    }
}
