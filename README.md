# LLM Usage for Windows

A native Windows system tray app (C# / WPF + WebView2) that shows your **Claude** (claude.ai), **OpenAI Codex** (chatgpt.com), **Cursor** (cursor.com), and **Gemini / Antigravity** usage limits.

Ported from [ClaudeUsageMenuBar](https://github.com/alanmarcero/ClaudeUsageMenuBar) for macOS.

## What it shows

- A dynamic system tray badge displaying your selected provider's current usage percentage (or Cursor on-demand spend), colored green, orange, or red based on your thresholds. Hover over the tray icon for a summary of all visible providers.
- A Windows 11-styled flyout popover with each provider's daily/session and weekly limits, live reset countdowns, plan badge, redeemable resets, Codex monthly credits, Cursor on-demand spend, Claude extra usage spend, and relative last-updated time (turns orange when stale).
- Provider selector chips at the top of the flyout to pick which provider appears in the system tray.
- **Model Price Cheat Sheet** window with search, platform filters, Hide/Show legacy toggle, sortable columns, and Cursor native vs. Other Models subgroups.

Your last reading is cached locally (`%LOCALAPPDATA%\LLM-Usage-Win\settings.json`), so usage shows immediately on launch instead of `--`.

## Logging in

- **Claude**: If Claude Code is signed in on Windows (`%USERPROFILE%\.claude\.credentials.json`), the app reads Claude usage with that login automatically (read-only; it never refreshes or invalidates Claude Code's token). Otherwise click the sign-in icon next to Claude to sign in via the embedded WebView2 window.
- **Gemini / Antigravity**: Reads the active OAuth token from `%USERPROFILE%\.gemini\antigravity-cli\antigravity-oauth-token`, Windows Credential Manager (`gemini:antigravity`), or `%USERPROFILE%\.gemini\oauth_creds.json`. If renewal is needed, it delegates to the Authenticode-verified Google-signed `agy.exe` CLI.
- **Cursor**: Reads your Cursor access token from Windows Credential Manager or `%APPDATA%\Cursor\User\globalStorage\state.vscdb` when available, or falls back to the embedded WebView2 window (`cursor.com/dashboard/usage`).
- **Codex**: Click the sign-in icon next to Codex to sign in to `chatgpt.com/settings/usage` in the embedded WebView2 window.

Each provider's WebView2 session lives in an isolated profile under `%LOCALAPPDATA%\LLM-Usage-Win\WebView2\<provider>`, so signing out of one never affects the others.

To hide a platform you do not use, uncheck it under **Platforms ▾** in the footer. Hidden platforms pause refreshing while keeping their saved login. At least one platform stays visible.

## Settings

Open **⋯ > Settings…** (or right-click the tray icon) to configure:

- Orange and red color threshold percentages (defaults: orange at 55%, red at 85%)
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
