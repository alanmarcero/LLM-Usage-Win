using System.Text;
using System.Text.Json;
using LlmUsageWin.Services;

namespace LlmUsageWin.Tests;

public sealed class CursorUsageApiTests
{
    private static readonly TimeZoneInfo Eastern = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");

    private const string EnterpriseBody = """
    {
      "billingCycleEnd": "2026-12-20T16:25:10.000Z",
      "membershipType": "enterprise",
      "individualUsage": {
        "plan": {
          "enabled": true,
          "used": 2000,
          "limit": 2000,
          "autoPercentUsed": 3.9095238095238094,
          "apiPercentUsed": 59.714999999999996,
          "totalPercentUsed": 12.8384
        },
        "onDemand": { "enabled": true, "used": 0, "limit": null }
      },
      "teamUsage": { "onDemand": { "enabled": true, "used": 145292, "limit": 2040000 } }
    }
    """;

    [Fact]
    public void UsageResult_MapsPoolsResetAndPersonalOnDemand()
    {
        var result = CursorUsageApi.UsageResult(Encoding.UTF8.GetBytes(EnterpriseBody), 200, Eastern);

        Assert.True(result.Success);
        Assert.Equal(13, result.Percentage);
        Assert.Equal(60, result.WeeklyPercentage);
        Assert.Equal(4, result.SonnetWeeklyPercentage);
        Assert.Equal("Cursor Models", result.SonnetWeeklyLabel);
        Assert.Equal("Resets Dec 20, 2026 11:25 AM", result.ResetTime);
        Assert.Equal("Resets Dec 20, 2026 11:25 AM", result.WeeklyResetTime);
        Assert.Equal("Enterprise", result.PlanName);
        Assert.Equal(0.0, result.OnDemandUsed!.Value, 3);
    }

    [Fact]
    public void UsageResult_PrefersPersonalOnDemandAndFormatsPlanName()
    {
        const string body = """
        {
          "billingCycleEnd": "2026-12-20T16:25:10.000Z",
          "membershipType": "pro_plus",
          "individualUsage": {
            "plan": { "autoPercentUsed": 10, "apiPercentUsed": 90, "totalPercentUsed": 15.4 },
            "onDemand": { "enabled": true, "used": 1234, "limit": null }
          },
          "teamUsage": { "onDemand": { "used": 86000, "limit": 1000000 } }
        }
        """;

        var result = CursorUsageApi.UsageResult(Encoding.UTF8.GetBytes(body), 200, Eastern);

        Assert.Equal(12.34, result.OnDemandUsed!.Value, 3);
        Assert.Equal("Pro Plus", result.PlanName);
        Assert.Equal(15, result.Percentage);
    }

    [Fact]
    public void UsageResult_FallsBackToCentsWhenPercentsAreMissing()
    {
        const string body = """{"individualUsage":{"plan":{"used":500,"limit":2000}}}""";
        var result = CursorUsageApi.UsageResult(Encoding.UTF8.GetBytes(body), 200);

        Assert.True(result.Success);
        Assert.Equal(25, result.Percentage);
        Assert.Null(result.SonnetWeeklyLabel);
    }

    [Fact]
    public void UsageResult_Handles401And503()
    {
        var unauth = CursorUsageApi.UsageResult([], 401);
        Assert.False(unauth.Success);
        Assert.Equal(CursorUsageApi.ExpiredLoginMessage, unauth.Error);

        var err = CursorUsageApi.UsageResult(Encoding.UTF8.GetBytes("busy"), 503);
        Assert.Equal("Cursor usage request failed (HTTP 503). Will retry automatically.", err.Error);
    }

    [Fact]
    public void SessionCookie_UsesSubjectUserId()
    {
        var token = BuildJwt(new Dictionary<string, object> { ["sub"] = "auth0|user_abc", ["exp"] = 1_900_000_000 });
        var cookie = CursorUsageApi.SessionCookie(token);

        Assert.Equal($"WorkosCursorSessionToken=user_abc%3A%3A{Uri.EscapeDataString(token)}", cookie);
    }

    [Fact]
    public async Task FetchResult_ExpiredLogin_SkipsRequest()
    {
        var token = BuildJwt(new Dictionary<string, object> { ["sub"] = "auth0|user_abc", ["exp"] = 100 });
        var login = new CursorUsageApi.Login(token, DateTimeOffset.FromUnixTimeSeconds(100));

        var result = await CursorUsageApi.FetchResultAsync(login, now: DateTimeOffset.FromUnixTimeSeconds(200));
        Assert.False(result.Success);
        Assert.Equal(CursorUsageApi.ExpiredLoginMessage, result.Error);
    }

    private static string BuildJwt(Dictionary<string, object> payload)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(payload);
        var encoded = Convert.ToBase64String(json).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        return $"e30.{encoded}.sig";
    }
}
