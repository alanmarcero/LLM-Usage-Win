using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using LlmUsageWin.Services;

namespace LlmUsageWin.Tests;

public sealed class GeminiUsageApiTests : IDisposable
{
    private static readonly TimeZoneInfo Eastern = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");

    private const string QuotaBody = """
    {
      "groups": [
        {
          "buckets": [
            {"bucketId":"gemini-weekly","displayName":"Weekly Limit Remaining","window":"weekly","resetTime":"2026-11-11T20:23:00Z","remainingFraction":0.98265845},
            {"bucketId":"gemini-5h","displayName":"Five Hour Limit Remaining","window":"5h","resetTime":"2026-11-06T04:08:12Z","remainingFraction":0.97083074}
          ],
          "displayName": "Gemini Models"
        },
        {
          "buckets": [
            {"bucketId":"3p-weekly","displayName":"Weekly Limit Remaining","window":"weekly","resetTime":"2026-11-13T02:27:55Z","remainingFraction":1},
            {"bucketId":"3p-5h","displayName":"Five Hour Limit Remaining","window":"5h","resetTime":"2026-11-06T07:27:55Z","remainingFraction":1}
          ],
          "displayName": "Claude and GPT models"
        },
        {
          "buckets": [
            {"bucketId":"gemini-argon-wtu-weekly","displayName":"Gemini 4 Argon Weekly Limit","window":"weekly","resetTime":"2026-11-12T18:23:27Z","remainingFraction":0.45134985}
          ],
          "displayName": "Gemini 4 Argon"
        }
      ]
    }
    """;

    public void Dispose()
    {
        GeminiUsageApi.OnRefreshLogin = null;
    }

    [Fact]
    public void ParseLogin_DecodesBase64HexRawJsonAndUtf16()
    {
        const string json = """
        {
          "token": {
            "access_token": "ya29.fake-token",
            "refresh_token": "1//fake-refresh",
            "expiry": "2026-10-21T18:10:00.518907Z"
          },
          "auth_method": "consumer",
          "id_token_email": "alan@example.com",
          "user_tier": "g1-pro-tier"
        }
        """;

        var b64 = "go-keyring-base64:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(json)) + "\n";
        var fromB64 = GeminiUsageApi.ParseLogin(Encoding.UTF8.GetBytes(b64));
        Assert.Equal("ya29.fake-token", fromB64?.AccessToken);
        Assert.Equal("1//fake-refresh", fromB64?.RefreshToken);
        Assert.Equal("alan@example.com", fromB64?.Email);
        Assert.Equal("g1-pro-tier", fromB64?.UserTier);

        var hexJson = """{"token":{"access_token":"ya29.hex"}}""";
        var hex = "go-keyring-encoded:" + Convert.ToHexString(Encoding.UTF8.GetBytes(hexJson)).ToLowerInvariant();
        Assert.Equal("ya29.hex", GeminiUsageApi.ParseLogin(Encoding.UTF8.GetBytes(hex))?.AccessToken);

        var utf16 = Encoding.Unicode.GetBytes("""{"token":{"access_token":"ya29.utf16"}}""");
        Assert.Equal("ya29.utf16", GeminiUsageApi.ParseLogin(utf16)?.AccessToken);

        var oauthCreds = Encoding.UTF8.GetBytes("""{"access_token":"ya29.flat","refresh_token":"rt","expiry_date":1763391512000}""");
        var flat = GeminiUsageApi.ParseLogin(oauthCreds);
        Assert.Equal("ya29.flat", flat?.AccessToken);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(1763391512000), flat?.ExpiresAt);

        Assert.Null(GeminiUsageApi.ParseLogin(Encoding.UTF8.GetBytes("""{"token":{"access_token":""}}""")));
    }

    [Fact]
    public void UsageResult_MapsSharedAndThirdPartyWithoutFakeCarbonBar()
    {
        const string livePro = """
        {
          "groups": [
            {
              "buckets": [
                {"bucketId":"gemini-weekly","window":"weekly","resetTime":"2026-11-30T21:23:29Z","remainingFraction":0.8451861},
                {"bucketId":"gemini-5h","window":"5h","resetTime":"2026-11-24T19:39:07Z","remainingFraction":0.5834793}
              ],
              "displayName": "Gemini Models",
              "description": "Models within this group: Gemini 4 Neon, Gemini 4 Carbon, Gemini 4 Argon, Gemini 4 Hydrogen, Gemini 3.8 Flash"
            },
            {
              "buckets": [
                {"bucketId":"3p-weekly","window":"weekly","resetTime":"2026-11-25T03:23:46Z","remainingFraction":0},
                {"bucketId":"3p-5h","window":"5h","resetTime":"2026-11-24T23:12:48Z","disabled":true,"remainingFraction":1}
              ],
              "displayName": "Claude and GPT models",
              "description": "Models within this group: Claude Opus 5.5, Claude Sonnet 5.5, GPT-OSS 120B"
            }
          ]
        }
        """;
        const string models = """
        {
          "models": {
            "gemini-4-carbon-medium": {
              "displayName": "Gemini 4 Carbon (Medium)",
              "quotaInfo": {"remainingFraction":0.5834793,"resetTime":"2026-11-24T19:39:07Z"}
            }
          }
        }
        """;

        var result = GeminiUsageApi.UsageResult(
            Encoding.UTF8.GetBytes(livePro),
            Encoding.UTF8.GetBytes(models),
            200, "alan@example.com", "Google AI Pro", Eastern);

        Assert.True(result.Success);
        Assert.Equal(42, result.Percentage);
        Assert.Equal("Resets Nov 24, 2026 2:39 PM", result.ResetTime);
        Assert.Equal(15, result.WeeklyPercentage);
        Assert.Equal("Resets Nov 30, 2026 4:23 PM", result.WeeklyResetTime);
        Assert.Null(result.DesignDailyPercentage);
        Assert.Equal("Session (Opus / Sonnet)", result.DesignDailyLabel);
        Assert.Equal(100, result.SonnetWeeklyPercentage);
        Assert.Equal("Weekly (Opus / Sonnet)", result.SonnetWeeklyLabel);
        Assert.Empty(result.GeminiExtraRows);
    }

    [Fact]
    public void UsageResult_BuildsExtraRowsForDedicatedGroupAndStandaloneModel()
    {
        const string dedicated = """
        {
          "groups": [
            {
              "displayName": "Gemini Models",
              "description": "Models within this group: Gemini 4 Hydrogen, Gemini 3.8 Flash",
              "buckets": [
                {"bucketId":"gemini-5h","window":"5h","resetTime":"2026-11-24T19:39:07Z","remainingFraction":0.90},
                {"bucketId":"gemini-weekly","window":"weekly","resetTime":"2026-11-30T21:23:00Z","remainingFraction":0.80}
              ]
            },
            {
              "displayName": "Gemini 4 Carbon",
              "description": "Models within this group: Gemini 4 Carbon",
              "buckets": [
                {"bucketId":"carbon-5h","window":"5h","resetTime":"2026-11-24T20:00:00Z","remainingFraction":0.75},
                {"bucketId":"carbon-weekly","window":"weekly","resetTime":"2026-11-29T10:00:00Z","remainingFraction":0.65}
              ]
            }
          ]
        }
        """;
        const string standalone = """
        {
          "models": {
            "gemini-4-oxygen-medium": {
              "displayName": "Gemini 4 Oxygen (Medium)",
              "quotaInfo": {"remainingFraction":0.60,"resetTime":"2026-11-28T15:00:00Z"}
            }
          }
        }
        """;

        var result = GeminiUsageApi.UsageResult(
            Encoding.UTF8.GetBytes(dedicated),
            Encoding.UTF8.GetBytes(standalone),
            200, "alan@example.com", "Google AI Ultra", Eastern);

        Assert.Equal(["Session (Carbon)", "Weekly (Carbon)", "Weekly (Oxygen)"], result.GeminiExtraRows.Select(r => r.Label));
        Assert.Equal([25, 35, 40], result.GeminiExtraRows.Select(r => r.Percentage));
    }

    [Fact]
    public void UsageResult_TreatsOmittedRemainingFractionAs100PercentUsed()
    {
        const string body = """
        {"groups":[{"displayName":"Gemini Models","buckets":[{"bucketId":"gemini-5h","window":"5h","resetTime":"2026-11-06T04:08:12Z"}]}]}
        """;
        var res = GeminiUsageApi.UsageResult(Encoding.UTF8.GetBytes(body), null, 200, null, null, Eastern);
        Assert.True(res.Success);
        Assert.Equal(100, res.Percentage);
    }

    [Fact]
    public void ParsePlanName_AndProjectId()
    {
        var paid = Encoding.UTF8.GetBytes("""{"currentTier":{"id":"free-tier"},"paidTier":{"id":"g1-pro-tier","name":"Google AI Pro"}}""");
        Assert.Equal("Google AI Pro", GeminiUsageApi.ParsePlanName(paid));

        var free = Encoding.UTF8.GetBytes("""{"currentTier":{"id":"free-tier","name":"Antigravity"}}""");
        Assert.Equal("Free", GeminiUsageApi.ParsePlanName(free));

        Assert.Equal("Google AI Ultra", GeminiUsageApi.ParsePlanName([], "g1-ultra-tier"));
        Assert.Equal("aicode-consumers", GeminiUsageApi.ParseProjectId(Encoding.UTF8.GetBytes("""{"cloudaicompanionProject":"aicode-consumers"}""")));
        Assert.Equal("proj-obj", GeminiUsageApi.ParseProjectId(Encoding.UTF8.GetBytes("""{"cloudaicompanionProject":{"id":"proj-obj"}}""")));
    }

    [Fact]
    public async Task FetchResult_SendsProjectFromLoadCodeAssist_AndHandles401RefreshAndDailyFallback()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1_000_000);
        string? seenProject = null;
        int loadCodeAssistCalls = 0;

        GeminiUsageApi.OnRefreshLogin = login => login with
        {
            AccessToken = "ya29.renewed",
            ExpiresAt = now.AddHours(1)
        };

        using var client = new HttpClient(new MockHttpMessageHandler(req =>
        {
            var body = req.Content?.ReadAsStringAsync().GetAwaiter().GetResult() ?? "";
            if (req.RequestUri == GeminiUsageApi.LoadCodeAssistUri)
            {
                loadCodeAssistCalls++;
                if (loadCodeAssistCalls == 1)
                    return MockHttpMessageHandler.Json(HttpStatusCode.Unauthorized, """{"error":"unauthorized"}""");
                return MockHttpMessageHandler.Json(HttpStatusCode.OK, """{"cloudaicompanionProject":"aicode-consumers","paidTier":{"name":"Antigravity Starter Quota"}}""");
            }
            if (req.RequestUri == GeminiUsageApi.QuotaUri)
                return MockHttpMessageHandler.Json(HttpStatusCode.ServiceUnavailable, """{"error":"busy"}""");
            if (req.RequestUri == GeminiUsageApi.FallbackQuotaUri)
            {
                using var doc = JsonDocument.Parse(body);
                seenProject = doc.RootElement.TryGetProperty("project", out var p) ? p.GetString() : null;
                return MockHttpMessageHandler.Json(HttpStatusCode.OK, QuotaBody);
            }
            if (req.RequestUri == GeminiUsageApi.AvailableModelsUri || req.RequestUri == GeminiUsageApi.FallbackAvailableModelsUri)
                return MockHttpMessageHandler.Json(HttpStatusCode.OK, """{"models":{}}""");

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }));

        var login = new GeminiUsageApi.Login("ya29.stale", "rt-valid", now.AddMinutes(50), "consumer", "alan@example.com");
        var result = await GeminiUsageApi.FetchResultAsync(login, now, client);

        Assert.True(result.Success);
        Assert.Equal(2, loadCodeAssistCalls);
        Assert.Equal("aicode-consumers", seenProject);
        Assert.Equal("Antigravity Starter Quota", result.PlanName);
        Assert.Equal(3, result.Percentage);
    }

    [Fact]
    public void IsTrustedCliPath_RejectsTempAndUntrustedPaths()
    {
        var tempExe = Path.Combine(Path.GetTempPath(), "agy.exe");
        Assert.False(GeminiUsageApi.IsTrustedCliPath(tempExe));
        Assert.False(GeminiUsageApi.IsTrustedCliPath(@"C:\Windows\System32\cmd.exe"));
        Assert.False(GeminiUsageApi.IsTrustedCliPath(""));
    }
}
