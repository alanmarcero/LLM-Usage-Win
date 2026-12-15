# LLM Usage for Windows

A native Windows 11 system tray app (C# / WPF + WebView2) that shows your **Claude** (claude.ai), **OpenAI Codex** (chatgpt.com), **Cursor** (cursor.com), and **Gemini / Antigravity** usage limits.

Ported from [ClaudeUsageMenuBar](https://github.com/alanmarcero/ClaudeUsageMenuBar) for macOS.

## Preview

<p align="center">
  <img src="docs/screenshots/popover-dark.png" alt="LLM Usage Dark Flyout" width="320" />
  &nbsp;&nbsp;
  <img src="docs/screenshots/popover-light.png" alt="LLM Usage Light Flyout" width="320" />
</p>
<p align="center">
  <img src="docs/screenshots/prices-dark.png" alt="Model Price Cheat Sheet" width="440" />
  &nbsp;&nbsp;
  <img src="docs/screenshots/settings-dark.png" alt="Settings Window" width="280" />
</p>

## What it shows

- A multi-DPI dynamic system tray badge (`16/24/32/48px`) displaying your selected provider's live percentage (or Cursor on-demand spend), bottom progress bar strip, and green/orange/red threshold coloring. Hover over the icon for a summary of all visible providers.
- A Windows 11 Fluent flyout with segmented provider selector chips, elevated brand-accented provider cards, responsive gradient progress bars with threshold tick marks, live reset countdowns, plan badges, redeemable resets, Codex monthly credits, Cursor on-demand spend, Claude extra usage spend, and stale-aware freshness pills.
- **Model Price Cheat Sheet** window with search, provider filter chips, persisted Hide/Show legacy toggle, color-coded output pricing, per-platform sortable columns, and Cursor native vs. Other Models subgroups.
- Adaptive **System / Dark / Light** theming with native Windows 11 DWM rounded corners and dark titlebars.

Your last reading is cached locally (`%LOCALAPPDATA%\LLM-Usage-Win\settings.json`), so usage shows immediately on launch instead of `--`.

## Logging in

- **Claude**: If Claude Code is signed in on Windows (`%USERPROFILE%\.claude\.credentials.json`), the app reads Claude usage with that login automatically (read-only; it never refreshes or invalidates Claude Code's token). Otherwise click **Sign in** on the Claude card to sign in via the embedded WebView2 window.
- **Gemini / Antigravity**: Reads the active OAuth token from `%USERPROFILE%\.gemini\antigravity-cli\antigravity-oauth-token`, Windows Credential Manager (`gemini:antigravity`), or `%USERPROFILE%\.gemini\oauth_creds.json`. If renewal is needed, it delegates to the Authenticode-verified Google-signed `agy.exe` CLI.
- **Cursor**: Reads your Cursor access token from Windows Credential Manager or `%APPDATA%\Cursor\User\globalStorage\state.vscdb` when available, or falls back to the embedded WebView2 window (`cursor.com/dashboard/usage`).
- **Codex**: Click **Sign in** on the Codex card to sign in to `chatgpt.com/settings/usage` in the embedded WebView2 window.

Each provider's WebView2 session lives in an isolated profile under `%LOCALAPPDATA%\LLM-Usage-Win\WebView2\<provider>`, so signing out of one never affects the others.

To hide a platform you do not use, toggle it off under **Platforms ▾** in the footer. Hidden platforms pause refreshing while keeping their saved login. At least one platform stays visible.

## Settings

Open **⋯ > Settings…** (or right-click the tray icon) to configure:

- Orange and red color threshold percentages with live 3-zone spectrum and tray badge previews (defaults: orange at 55%, red at 85%)
- App theme (**System**, **Dark**, or **Light**)
- Launch automatically when Windows starts (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`)
- Automatic GitHub release update checks

## Security & Cache Management

- Embedded WebView2 windows enforce a strict HTTPS and per-provider OAuth/SSO host allowlist; unknown external links open in your default browser.
- The usage browser address bar includes an HTTPS lock badge with a TLS certificate details popover and direct access to Windows' native certificate viewer.
- HTTP response caches are purged automatically on the first refresh after launch and roughly once per hour thereafter while preserving signed-in cookies and storage.

## Building from source

### Prerequisites

- Windows 10 or Windows 11 (x64)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Microsoft Edge WebView2 Runtime (pre-installed on Windows 11 and modern Windows 10)

### Run & Test

```powershell
dotnet test
dotnet run --project src\LlmUsageWin\LlmUsageWin.csproj
```

### Build a Release Zip

```powershell
# Framework-dependent build (requires .NET 8 Desktop Runtime):
.\scripts\build-release.ps1

# Self-contained build (no .NET runtime prerequisite):
.\scripts\build-release.ps1 -SelfContained
```

Output is written to `release\LLM-Usage-Win-<version>-win-x64.zip`.

## License

MIT
