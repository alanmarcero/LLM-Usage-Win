# LLM Usage for Windows

A native Windows 11 system tray app (C# / WPF + WebView2) that displays live usage limits, reset countdowns, and API token pricing for **Claude** (claude.ai), **OpenAI Codex** (chatgpt.com), **Cursor** (cursor.com), and **Gemini / Antigravity**.

Ported from [LLMUsageMenuBar](https://github.com/alanmarcero/LLMUsageMenuBar) for macOS.

![LLM Usage for Windows dark flyout, light flyout, Model Price Cheat Sheet, and Settings](docs/screenshots/preview.png)

## Features

- Multi-DPI dynamic system tray badge (`16/24/32/48px`) displaying your active provider's percentage (or Cursor on-demand spend), a bottom progress strip, and green/orange/red threshold colors. Hovering over the tray icon shows a tooltip with all visible providers.
- Windows 11 Fluent flyout with segmented provider selector chips, brand-accented provider cards, gradient progress bars with threshold tick marks, live reset countdowns, plan badges, and stale-aware freshness pills.
- Model Price Cheat Sheet window across 59 models and 4 platforms, with search, platform filter chips, persisted Hide/Show legacy toggle, color-coded output pricing, per-platform sortable columns, and Cursor native vs. Other Models subgroups.
- Adaptive System, Dark, and Light theming with Windows 11 DWM rounded corners and dark titlebars.
- Cached readings stored at `%LOCALAPPDATA%\LLM-Usage-Win\settings.json` so usage appears immediately on launch instead of `--`.

| Provider | Tracked metrics |
| --- | --- |
| Claude | Session, Weekly, Weekly (Sonnet), redeemable resets with an Open Reset UI button, monthly extra usage spend, and a tray badge metric picker. |
| Codex | Session, Weekly, redeemable resets, monthly credit tracking with estimated USD spend, and a tray badge metric picker. |
| Cursor | Other Models, Cursor Models, billing cycle countdown, on-demand spend, and a tray badge metric picker. |
| Gemini / Antigravity | Session, Weekly, standalone model pools, Opus / Sonnet Session and Weekly pools, and a tray badge metric picker. |

## Individual views

<p align="center">
  <img src="docs/screenshots/popover-dark.png" alt="Dark flyout" width="320" />
  &nbsp;&nbsp;
  <img src="docs/screenshots/popover-light.png" alt="Light flyout" width="320" />
</p>
<p align="center">
  <img src="docs/screenshots/prices-dark.png" alt="Model Price Cheat Sheet" width="440" />
  &nbsp;&nbsp;
  <img src="docs/screenshots/settings-dark.png" alt="Settings window" width="280" />
</p>

## Logging in

| Provider | How authentication works |
| --- | --- |
| Claude | Reads `%USERPROFILE%\.claude\.credentials.json` automatically if Claude Code is signed in (read-only; it never refreshes or invalidates Claude Code's token). Otherwise click **Sign in** on the Claude card to sign in via the embedded WebView2 window. |
| Codex | Click **Sign in** on the Codex card to sign in to `chatgpt.com/settings/usage` in the embedded WebView2 window. |
| Cursor | Reads your Cursor access token from Windows Credential Manager or `%APPDATA%\Cursor\User\globalStorage\state.vscdb`, or falls back to `cursor.com/dashboard/usage` in WebView2. |
| Gemini / Antigravity | Reads the active OAuth token from `%USERPROFILE%\.gemini\antigravity-cli\antigravity-oauth-token`, Windows Credential Manager (`gemini:antigravity`), or `%USERPROFILE%\.gemini\oauth_creds.json`. Renewals delegate to an Authenticode-verified Google-signed `agy.exe`. |

Each provider's WebView2 profile is stored separately under `%LOCALAPPDATA%\LLM-Usage-Win\WebView2\<provider>`, so signing out of one provider does not affect the others. Use **Platforms** in the footer to hide unused providers while keeping their saved logins; hidden providers pause refreshing and at least one stays visible.

## Settings

Open `... -> Settings...` (or right-click the tray icon) to configure:

- Orange and red color threshold percentages with a live 3-zone bar and tray badge preview (defaults: orange at 55%, red at 85%).
- App theme (**System**, **Dark**, or **Light**).
- Launch automatically at Windows startup (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`).
- Automatic GitHub release update checks.

## Security and cache management

- Embedded WebView2 windows enforce an HTTPS and per-provider OAuth/SSO host allowlist; unknown external links open in your default browser.
- The usage browser address bar includes an HTTPS lock button with TLS certificate details and access to the native Windows certificate viewer.
- HTTP response caches purge automatically on the first refresh after launch and roughly once an hour afterward without clearing signed-in cookies or storage.

## Building from source

### Prerequisites

- Windows 10 or Windows 11 (x64)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Microsoft Edge WebView2 Runtime (included on Windows 11 and modern Windows 10)

### Run and test

```powershell
dotnet test
dotnet run --project src\LlmUsageWin\LlmUsageWin.csproj
```

### Build a release archive

```powershell
# Framework-dependent build (requires .NET 8 Desktop Runtime):
.\scripts\build-release.ps1

# Self-contained build (no .NET runtime prerequisite):
.\scripts\build-release.ps1 -SelfContained
```

Archives are written to `release\LLM-Usage-Win-<version>-win-x64.zip`.

## License

MIT — see [LICENSE](LICENSE) and [THIRD_PARTY.md](THIRD_PARTY.md).. See [LICENSE](LICENSE).
