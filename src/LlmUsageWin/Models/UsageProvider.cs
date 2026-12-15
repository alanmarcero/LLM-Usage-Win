namespace LlmUsageWin.Models;

/// <summary>
/// Provider descriptor (URL, badge glyph, OAuth hosts, scraping script),
/// keeping the rest of the application provider-agnostic.
/// </summary>
public sealed class UsageProvider
{
    public string Id { get; }
    public string DisplayName { get; }
    public string BadgeGlyph { get; }
    public string PrimaryHost { get; }
    public Uri UsageUri { get; }
    public string UsagePathFragment { get; }
    public IReadOnlyList<string> LoginPaths { get; }
    public IReadOnlyList<string> OAuthHostSuffixes { get; }
    public IReadOnlyList<string> DataRecordTokens { get; }
    public string ScrapingScript { get; }
    public bool ReadsClaudeCodeLogin { get; }
    public bool ReadsGeminiLogin { get; }
    public string PrimaryLabel { get; }
    public string? SecondaryLabel { get; }
    public bool WeeklyBlocksPrimary { get; }

    public UsageProvider(
        string id,
        string displayName,
        string badgeGlyph,
        string primaryHost,
        Uri usageUri,
        string usagePathFragment,
        IReadOnlyList<string> loginPaths,
        IReadOnlyList<string> oauthHostSuffixes,
        IReadOnlyList<string> dataRecordTokens,
        string scrapingScript,
        bool readsClaudeCodeLogin,
        bool readsGeminiLogin,
        string primaryLabel,
        string? secondaryLabel,
        bool weeklyBlocksPrimary)
    {
        Id = id;
        DisplayName = displayName;
        BadgeGlyph = badgeGlyph;
        PrimaryHost = primaryHost;
        UsageUri = usageUri;
        UsagePathFragment = usagePathFragment;
        LoginPaths = loginPaths;
        OAuthHostSuffixes = oauthHostSuffixes;
        DataRecordTokens = dataRecordTokens;
        ScrapingScript = scrapingScript;
        ReadsClaudeCodeLogin = readsClaudeCodeLogin;
        ReadsGeminiLogin = readsGeminiLogin;
        PrimaryLabel = primaryLabel;
        SecondaryLabel = secondaryLabel;
        WeeklyBlocksPrimary = weeklyBlocksPrimary;
    }

    public bool IsUsagePage(Uri? url)
    {
        if (url is null || !string.Equals(url.Scheme, "https", StringComparison.OrdinalIgnoreCase) || !IsPrimaryHost(url.Host))
            return false;

        var lowered = url.AbsoluteUri.ToLowerInvariant();
        if (IsLoginPage(lowered) || lowered.Contains("/callback") || lowered.Contains("/oauth"))
            return false;

        if (lowered.Contains(UsagePathFragment.ToLowerInvariant()))
            return true;

        if (Id == "cursor")
        {
            return lowered.Contains("/dashboard/spending")
                || lowered.Contains("tab=spending")
                || lowered.Contains("tab=usage");
        }

        return false;
    }

    public bool IsUsagePage(string? urlString) =>
        Uri.TryCreate(urlString, UriKind.Absolute, out var uri) && IsUsagePage(uri);

    public bool IsAllowedHost(string? host)
    {
        if (string.IsNullOrWhiteSpace(host)) return false;
        var lowered = host.ToLowerInvariant();
        return OAuthHostSuffixes.Any(suffix =>
            lowered == suffix || lowered.EndsWith("." + suffix, StringComparison.Ordinal));
    }

    public bool IsPrimaryHost(string? host)
    {
        if (string.IsNullOrWhiteSpace(host)) return false;
        var lowered = host.ToLowerInvariant();
        return lowered == PrimaryHost || lowered.EndsWith("." + PrimaryHost, StringComparison.Ordinal);
    }

    public bool CanScrapeUsageFromUrl(Uri? url)
    {
        if (url is null || !string.Equals(url.Scheme, "https", StringComparison.OrdinalIgnoreCase) || !IsPrimaryHost(url.Host))
            return false;

        var urlString = url.AbsoluteUri.ToLowerInvariant();
        if (IsLoginPage(urlString) || urlString.Contains("/callback") || urlString.Contains("/oauth"))
            return false;

        return Id == "cursor";
    }

    public bool IsOAuthHandshakeUrl(Uri? url)
    {
        if (url is null) return false;
        var urlString = url.AbsoluteUri.ToLowerInvariant();
        if (IsUsagePage(url) || IsLoginPage(urlString) || urlString.Contains("/callback"))
            return false;

        return IsAllowedHost(url.Host);
    }

    public bool IsLoginPage(string urlString)
    {
        var lowered = urlString.ToLowerInvariant();
        if (lowered.Contains("/callback") || lowered.Contains("/oauth"))
            return false;
        return LoginPaths.Any(path => lowered.Contains(path.ToLowerInvariant()));
    }

    public static readonly string[] SharedSsoHosts =
    [
        "google.com", "googleapis.com", "gstatic.com",
        "apple.com", "icloud.com",
        "microsoftonline.com", "microsoft.com", "live.com",
        "okta.com", "auth0.com",
        "clerk.dev", "clerk.accounts.dev"
    ];

    public static readonly UsageProvider Claude = new(
        id: "claude",
        displayName: "Claude",
        badgeGlyph: "CL",
        primaryHost: "claude.ai",
        usageUri: new Uri("https://claude.ai/settings/usage"),
        usagePathFragment: "/settings/usage",
        loginPaths: ["/login", "/signin"],
        oauthHostSuffixes: ["claude.ai", "anthropic.com", .. SharedSsoHosts],
        dataRecordTokens: ["claude", "anthropic"],
        scrapingScript: ScrapingScripts.Claude,
        readsClaudeCodeLogin: true,
        readsGeminiLogin: false,
        primaryLabel: "Session",
        secondaryLabel: "Weekly",
        weeklyBlocksPrimary: true
    );

    public static readonly UsageProvider Codex = new(
        id: "codex",
        displayName: "Codex",
        badgeGlyph: "</>",
        primaryHost: "chatgpt.com",
        usageUri: new Uri("https://chatgpt.com/settings/usage"),
        usagePathFragment: "settings/usage",
        loginPaths: ["/login", "/auth/login", "/auth"],
        oauthHostSuffixes: ["chatgpt.com", "openai.com", "oaistatic.com", "oaiusercontent.com", .. SharedSsoHosts],
        dataRecordTokens: ["openai", "chatgpt", "oaistatic"],
        scrapingScript: ScrapingScripts.Codex,
        readsClaudeCodeLogin: false,
        readsGeminiLogin: false,
        primaryLabel: "Session",
        secondaryLabel: "Weekly",
        weeklyBlocksPrimary: true
    );

    public static readonly UsageProvider Cursor = new(
        id: "cursor",
        displayName: "Cursor",
        badgeGlyph: "CU",
        primaryHost: "cursor.com",
        usageUri: new Uri("https://cursor.com/dashboard/usage"),
        usagePathFragment: "/dashboard/usage",
        loginPaths: ["/login", "/signin", "/api/auth/login"],
        oauthHostSuffixes:
        [
            "cursor.com", "cursor.sh", "workos.com", "workoscdn.com",
            "stripe.com", "onetrust.com", "cookielaw.org", "imgix.net",
            "hcaptcha.com", "challenges.cloudflare.com", "cloudflare.com",
            "github.com",
            .. SharedSsoHosts
        ],
        dataRecordTokens: ["cursor"],
        scrapingScript: ScrapingScripts.Cursor,
        readsClaudeCodeLogin: false,
        readsGeminiLogin: false,
        primaryLabel: "Included",
        secondaryLabel: "Other Models",
        weeklyBlocksPrimary: false
    );

    public static readonly UsageProvider Gemini = new(
        id: "gemini",
        displayName: "Gemini",
        badgeGlyph: "✦",
        primaryHost: "aistudio.google.com",
        usageUri: new Uri("https://aistudio.google.com/spend"),
        usagePathFragment: "/spend",
        loginPaths: ["/login", "/signin", "accounts.google.com"],
        oauthHostSuffixes: ["aistudio.google.com", "gemini.google.com", .. SharedSsoHosts],
        dataRecordTokens: ["google", "aistudio", "gemini"],
        scrapingScript: ScrapingScripts.Gemini,
        readsClaudeCodeLogin: false,
        readsGeminiLogin: true,
        primaryLabel: "Session",
        secondaryLabel: "Weekly",
        weeklyBlocksPrimary: true
    );

    public static IReadOnlyList<UsageProvider> All { get; } = [Claude, Codex, Cursor, Gemini];
}

public static class ScrapingScripts
{
    public const string DescribeResets = """
        const describeResets = (buttons) => buttons.map(button => {
            let row = button.parentElement;
            while (row && row !== document.body && !/Expires\s/.test(row.textContent)) row = row.parentElement;
            if (!row || row === document.body || buttons.some(other => other !== button && row.contains(other))) {
                return { title: null, expires: null };
            }
            const walker = document.createTreeWalker(row, NodeFilter.SHOW_TEXT);
            const parts = [];
            while (walker.nextNode()) if (!button.contains(walker.currentNode)) parts.push(walker.currentNode.textContent);
            const match = normalizeText(parts.join(' ')).match(/^(.*?)\s*\bExpires\s+(.+)$/);
            return { title: match?.[1] || null, expires: match?.[2] || null };
        });
        """;

    public static readonly string ClaudeResets = $$"""
        const resetButtonPattern = /^(reset for free|use reset|reset now|reset)$/i;
        const normalizeText = (v) => (v || '').replace(/\s+/g, ' ').trim();
        const resetButtons = () => Array.from(document.querySelectorAll('button,[role="button"]'))
            .filter(el => resetButtonPattern.test(normalizeText(el.textContent)));
        {{DescribeResets}}

        let buttons = resetButtons();
        for (let i = 0; i < 40 && buttons.length === 0; i++) {
            await new Promise(r => setTimeout(r, 250));
            buttons = resetButtons();
        }
        const resets = describeResets(buttons);

        return {
            availableResets: buttons.length,
            resets,
            debug: JSON.stringify({
                availableResets: buttons.length,
                buttonTexts: buttons.map(el => normalizeText(el.textContent)),
                resets,
                url: location.href
            })
        };
        """;

    public const string Claude = """
        const result = {
            success: false,
            percentage: null,
            resetTime: null,
            weeklyPercentage: null,
            weeklyResetTime: null,
            sonnetWeeklyPercentage: null,
            sonnetWeeklyResetTime: null,
            designWeeklyPercentage: null,
            designWeeklyResetTime: null,
            email: null,
            orgName: null,
            planName: null,
            error: null,
            debug: ''
        };

        const sleep = (ms) => new Promise(r => setTimeout(r, ms));
        const limitLabels = ['Current session', 'All models', 'Sonnet only', 'Claude Design'];
        const textSelector = 'span,p,div,h1,h2,h3,h4,a,button';

        const readAccountFromIDB = () => new Promise((resolve) => {
            try {
                const req = indexedDB.open('keyval-store');
                req.onerror = () => resolve(null);
                req.onsuccess = () => {
                    try {
                        const db = req.result;
                        const tx = db.transaction('keyval', 'readonly');
                        const store = tx.objectStore('keyval');
                        const get = store.get('react-query-cache');
                        get.onerror = () => resolve(null);
                        get.onsuccess = () => resolve(get.result || null);
                    } catch (e) {
                        resolve(null);
                    }
                };
                setTimeout(() => resolve(null), 2000);
            } catch (e) {
                resolve(null);
            }
        });

        const findHeading = () => Array.from(document.querySelectorAll('h1, h2, h3'))
            .find(h => (h.textContent || '').trim().toLowerCase().includes('usage limits'));

        const pageHasUsage = () => {
            const bodyText = document.body.innerText || document.body.textContent || '';
            return /%\s*used/i.test(bodyText) ||
                (document.querySelector('[role="progressbar"]') !== null && limitLabels.some(label => bodyText.includes(label)));
        };

        const cacheHasAccount = (cache) => {
            const queries = cache && cache.clientState && cache.clientState.queries;
            if (!Array.isArray(queries)) return false;
            return queries.some(q => {
                const key = q && q.queryKey;
                if (!Array.isArray(key) || key[0] !== 'current_account') return false;
                return !!(q.state && q.state.data && q.state.data.account);
            });
        };

        const pollAttempts = 60;
        const pollIntervalMs = 250;
        const logs = [];

        const normalizeText = (value) => (value || '').replace(/\s+/g, ' ').trim();

        const getTexts = (container, selector = textSelector) => Array.from(container.querySelectorAll(selector))
            .map(el => normalizeText(el.textContent))
            .filter(text => text && text.length <= 180);

        const labelMatches = (text, label) => {
            const normalized = normalizeText(text).toLowerCase();
            const expected = label.toLowerCase();
            return normalized === expected || normalized.startsWith(expected + ' ');
        };

        const choosePlanLabel = (texts, progressCount) => {
            if (progressCount !== 1) return null;
            const matches = limitLabels.filter(label => texts.some(text => labelMatches(text, label)));
            return matches.length === 1 ? matches[0] : null;
        };

        const parsePercentage = (value) => {
            if (value === null || value === undefined) return null;
            const match = String(value).match(/(\d+(?:\.\d+)?)/);
            return match ? Math.round(Number(match[1])) : null;
        };

        const getProgressPercentage = (progressBar) => {
            const ariaNow = parsePercentage(progressBar.getAttribute('aria-valuenow'));
            if (ariaNow !== null) return ariaNow;

            const ariaText = parsePercentage(progressBar.getAttribute('aria-valuetext'));
            if (ariaText !== null) return ariaText;

            const fill = Array.from(progressBar.children).find(child => child.style && child.style.width);
            return fill ? parsePercentage(fill.style.width) : null;
        };

        const findPlanRowForProgressBar = (progressBar) => {
            let node = progressBar.parentElement;
            while (node && node !== document.body) {
                const progressCount = node.querySelectorAll('[role="progressbar"]').length;
                const label = choosePlanLabel(getTexts(node), progressCount);
                if (label) return { row: node, label };
                node = node.parentElement;
            }
            return null;
        };

        const findGroupByHeading = (row, heading) => {
            let node = row.parentElement;
            while (node && node !== document.body) {
                if (getTexts(node, 'h1,h2,h3,h4').some(text => text === heading)) return node;
                node = node.parentElement;
            }
            return null;
        };

        const findResetTextInTexts = (texts) => {
            const startsWithReset = texts.find(text => /^resets?\b/i.test(text));
            if (startsWithReset) return startsWithReset;
            return texts.find(text => /\b\d+\s*(?:days?|d|hours?|hrs?|hr|h|minutes?|mins?|min)\b/i.test(text)) || null;
        };

        const findResetText = (label, row) => {
            const directReset = findResetTextInTexts(getTexts(row));
            if (directReset) return directReset;

            if (label === 'All models' || label === 'Sonnet only' || label === 'Claude Design') {
                const weeklyGroup = findGroupByHeading(row, 'Weekly limits');
                if (weeklyGroup) return findResetTextInTexts(getTexts(weeklyGroup));
            }

            return null;
        };

        const getProgressRowData = (labelText) => {
            const progressBars = Array.from(document.querySelectorAll('[role="progressbar"]'));
            for (const progressBar of progressBars) {
                const planRow = findPlanRowForProgressBar(progressBar);
                if (!planRow || planRow.label !== labelText) continue;

                const percentage = getProgressPercentage(progressBar);
                const resetTime = findResetText(labelText, planRow.row);
                logs.push(`Progressbar data for "${labelText}": %=${percentage}, reset=${resetTime}`);
                return { percentage, resetTime };
            }

            logs.push(`Progressbar row for "${labelText}" not found`);
            return null;
        };

        const getTextRowData = (labelText) => {
            const allElements = Array.from(document.querySelectorAll(textSelector));
            const labelEl = allElements.find(el => labelMatches(el.textContent, labelText));

            if (!labelEl) {
                logs.push(`Label "${labelText}" not found`);
                return null;
            }

            let row = labelEl.parentElement;
            while (row && row !== document.body) {
                const text = row.textContent || '';
                const hasUsage = /\d+(?:\.\d+)?\s*%\s*used/i.test(text);
                const hasSingleLabel = limitLabels.filter(label => getTexts(row).some(t => labelMatches(t, label))).length === 1;
                if (hasUsage && hasSingleLabel) break;
                row = row.parentElement;
            }

            if (!row || row === document.body) {
                logs.push(`Text container for "${labelText}" not found`);
                return null;
            }

            const text = row.textContent || '';
            const percentMatch = text.match(/(\d+(?:\.\d+)?)\s*%\s*used/i);
            const resetTime = findResetText(labelText, row);
            logs.push(`Text data for "${labelText}": %=${percentMatch?.[1]}, reset=${resetTime}`);

            return {
                percentage: percentMatch ? Math.round(Number(percentMatch[1])) : null,
                resetTime: resetTime || null
            };
        };

        const findRowData = (labelText) => {
            const progressData = getProgressRowData(labelText);
            if (progressData && progressData.percentage !== null) return progressData;
            return getTextRowData(labelText);
        };

        try {
            let cache = null;
            for (let i = 0; i < pollAttempts; i++) {
                if (!cache || !cacheHasAccount(cache)) cache = await readAccountFromIDB();
                if ((findHeading() || pageHasUsage()) && (cacheHasAccount(cache) || pageHasUsage())) break;
                await sleep(pollIntervalMs);
            }

            const queries = (cache && cache.clientState && cache.clientState.queries) || [];
            for (const q of queries) {
                const key = q && q.queryKey;
                if (!Array.isArray(key) || key[0] !== 'current_account') continue;
                const acc = q.state && q.state.data && q.state.data.account;
                if (!acc) continue;
                if (!result.email && acc.email_address) result.email = acc.email_address;
                if (!result.orgName && Array.isArray(acc.memberships) && acc.memberships[0] && acc.memberships[0].organization) {
                    result.orgName = acc.memberships[0].organization.name || null;
                }
            }

            const heading = findHeading();
            if (heading) {
                logs.push(`Found heading: ${heading.textContent.trim()}`);
                const row = heading.parentElement;
                if (row) {
                    const badge = Array.from(row.children).find(el => el !== heading && el.textContent.trim());
                    if (badge) {
                        const text = badge.textContent.trim();
                        if (/^(Team|Pro|Free|Enterprise|Max|Business)$/i.test(text)) result.planName = text;
                    }
                }
            } else {
                logs.push('Heading "Your usage limits" not found');
            }

            const daily = findRowData('Current session');
            if (daily) {
                result.percentage = daily.percentage;
                result.resetTime = daily.resetTime;
            }

            const weekly = findRowData('All models');
            if (weekly) {
                result.weeklyPercentage = weekly.percentage;
                result.weeklyResetTime = weekly.resetTime;
            }

            const sonnet = findRowData('Sonnet only');
            if (sonnet) {
                result.sonnetWeeklyPercentage = sonnet.percentage;
                result.sonnetWeeklyResetTime = sonnet.resetTime;
            }

            const design = findRowData('Claude Design');
            if (design) {
                result.designWeeklyPercentage = design.percentage;
                result.designWeeklyResetTime = design.resetTime;
            }

            const allProgressbars = Array.from(document.querySelectorAll('[role="progressbar"]'));

            if (result.percentage === null) {
                const allText = document.body.innerText;
                const percentMatches = [...allText.matchAll(/(\d+)\s*%\s*used/gi)];
                if (percentMatches.length > 0) {
                    logs.push(`Fallback: Found ${percentMatches.length} percentages via global search`);
                    result.percentage = parseInt(percentMatches[0][1], 10);
                    if (percentMatches[1]) result.weeklyPercentage = parseInt(percentMatches[1][1], 10);
                    if (percentMatches[2]) result.sonnetWeeklyPercentage = parseInt(percentMatches[2][1], 10);
                }
            }

            if (result.percentage === null && allProgressbars.length > 0) {
                const ordered = allProgressbars
                    .map(pb => getProgressPercentage(pb))
                    .filter(p => p !== null);
                if (ordered.length > 0) {
                    logs.push(`Fallback: Using ${ordered.length} progressbars in document order`);
                    result.percentage = ordered[0] ?? null;
                    if (ordered[1] !== undefined) result.weeklyPercentage = ordered[1];
                    if (ordered[2] !== undefined) result.sonnetWeeklyPercentage = ordered[2];
                    if (ordered[3] !== undefined) result.designWeeklyPercentage = ordered[3];
                }
            }

            const progressbarDiagnostics = allProgressbars.slice(0, 10).map((pb, i) => ({
                index: i,
                ariaValueNow: pb.getAttribute('aria-valuenow'),
                ariaValueText: pb.getAttribute('aria-valuetext'),
                ariaLabel: pb.getAttribute('aria-label'),
                nearbyText: normalizeText(pb.parentElement?.parentElement?.textContent || pb.parentElement?.textContent || '').substring(0, 200)
            }));

            const headingDiagnostics = Array.from(document.querySelectorAll('h1, h2, h3, h4'))
                .map(h => normalizeText(h.textContent))
                .filter(Boolean)
                .slice(0, 30);

            const percentUsedMatches = [...((document.body.innerText || '').matchAll(/[^\n]{0,40}\d+\s*%\s*used[^\n]{0,40}/gi))]
                .map(m => normalizeText(m[0]))
                .slice(0, 10);

            result.debug = JSON.stringify({
                daily, weekly, sonnet, design,
                planName: result.planName,
                cacheHasAccount: cacheHasAccount(cache),
                usageHeadingFound: !!findHeading(),
                progressbarCount: allProgressbars.length,
                progressbars: progressbarDiagnostics,
                headings: headingDiagnostics,
                percentUsedMatches,
                logs,
                url: location.href
            }, null, 2);

            result.success = result.percentage !== null || result.email !== null;
            if (!result.success) result.error = 'No usage data found. Logs: ' + logs.join(' | ');

        } catch (e) {
            result.error = 'Script error: ' + e.message;
            result.debug += '\nException: ' + e.stack;
        }

        return result;
        """;

    public static readonly string Codex = $$"""
        const result = {
            success: false,
            percentage: null,
            resetTime: null,
            weeklyPercentage: null,
            weeklyResetTime: null,
            sonnetWeeklyPercentage: null,
            sonnetWeeklyResetTime: null,
            designWeeklyPercentage: null,
            designWeeklyResetTime: null,
            email: null,
            orgName: null,
            planName: null,
            availableResets: null,
            resets: [],
            creditsUsed: null,
            creditsLimit: null,
            error: null,
            debug: ''
        };

        const sleep = (ms) => new Promise(r => setTimeout(r, ms));
        const logs = [];
        const normalizeText = (v) => (v || '').replace(/\s+/g, ' ').trim();
        const hasLoadError = (t) => /could.{0,3}t load your usage/i.test(t);
        {{DescribeResets}}

        const bodyTextNow = () => document.body ? normalizeText(document.body.innerText || document.body.textContent || '') : '';

        const dailyLabelPattern = /^5\s*(?:-|–)?\s*hours? (?:usage )?limit$/i;
        const weeklyLabelPattern = /^weekly (?:usage )?limit$/i;
        const remainingPattern = /(\d+(?:\.\d+)?)\s*%\s*(?:remaining|left)\b/i;

        const findLimitSection = (labelPattern) => {
            const labels = Array.from(document.querySelectorAll('span,p,div,h1,h2,h3,h4'))
                .filter(el => {
                    const text = normalizeText(el.textContent);
                    return dailyLabelPattern.test(text) || weeklyLabelPattern.test(text);
                });
            for (const label of labels.filter(el => labelPattern.test(normalizeText(el.textContent)))) {
                for (let container = label.parentElement; container && container !== document.body; container = container.parentElement) {
                    if (labels.some(other => container.contains(other) && !labelPattern.test(normalizeText(other.textContent)))) break;
                    const walker = document.createTreeWalker(container, NodeFilter.SHOW_TEXT);
                    const parts = [];
                    while (walker.nextNode()) parts.push(walker.currentNode.textContent);
                    const section = normalizeText(parts.join(' '));
                    if (remainingPattern.test(section)) return section;
                }
            }
            return null;
        };

        const pageSettled = () => {
            if (hasLoadError(bodyTextNow())) return false;
            return findLimitSection(dailyLabelPattern) !== null || findLimitSection(weeklyLabelPattern) !== null;
        };

        try {
            let sawLoadError = false;
            for (let i = 0; i < 80; i++) {
                if (hasLoadError(bodyTextNow())) sawLoadError = true;
                if (pageSettled()) break;
                await sleep(250);
            }
            if (sawLoadError) logs.push('Encountered load-error state while polling');

            const bodyText = bodyTextNow();
            const allTexts = Array.from(document.querySelectorAll('span,p,div,h1,h2,h3,h4,li,td,th'))
                .map(el => normalizeText(el.textContent))
                .filter(t => t && t.length <= 120);

            const valueTokens = [...new Set(allTexts.filter(t =>
                /\d+\s*%/.test(t) ||
                /\$\s*\d/.test(t) ||
                /\d+\s*\/\s*\d+/.test(t) ||
                /\b(used|remaining|balance|credit|credits|limit|quota|reset)\b/i.test(t)
            ))].slice(0, 40);

            const findResetForLimit = (section) => {
                const clockReset = section.match(/\bresets?\s+(?:(?:Sun(?:day)?|Mon(?:day)?|Tue(?:sday)?|Wed(?:nesday)?|Thu(?:rsday)?|Fri(?:day)?|Sat(?:urday)?)\s+|(?:Jan(?:uary)?|Feb(?:ruary)?|Mar(?:ch)?|Apr(?:il)?|May|Jun(?:e)?|Jul(?:y)?|Aug(?:ust)?|Sep(?:tember)?|Oct(?:ober)?|Nov(?:ember)?|Dec(?:ember)?)\s+\d{1,2},\s*\d{4}(?:\s+at)?\s+)?\d{1,2}:\d{2}\s*(?:AM|PM)\b/i);
                if (clockReset) return normalizeText(clockReset[0]);

                const relativeReset = section.match(/\bresets?\s+(?:in\s+)?\d+\s*(?:days?|d|hours?|hrs?|hr|h|minutes?|mins?|min|m)(?:\s+\d+\s*(?:days?|d|hours?|hrs?|hr|h|minutes?|mins?|min|m)){0,2}/i);
                return relativeReset ? normalizeText(relativeReset[0]) : null;
            };

            const dailySection = findLimitSection(dailyLabelPattern);
            if (dailySection) {
                const remaining = dailySection.match(remainingPattern)[1];
                result.percentage = Math.round(100 - Number(remaining));
                result.resetTime = findResetForLimit(dailySection);
                logs.push(`Daily ${remaining}% remaining -> ${result.percentage}% used`);
            }

            const weeklySection = findLimitSection(weeklyLabelPattern);
            if (weeklySection) {
                const remaining = weeklySection.match(remainingPattern)[1];
                result.weeklyPercentage = Math.round(100 - Number(remaining));
                result.weeklyResetTime = findResetForLimit(weeklySection);
                logs.push(`Weekly ${remaining}% remaining -> ${result.weeklyPercentage}% used`);
            }

            const countAvailableResets = () => {
                if (!document.body) return null;
                const resetsWalker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT, {
                    acceptNode: (node) => /^(SCRIPT|STYLE)$/.test(node.parentElement?.tagName ?? '')
                        ? NodeFilter.FILTER_REJECT
                        : NodeFilter.FILTER_ACCEPT
                });
                const pageTextParts = [];
                while (resetsWalker.nextNode()) pageTextParts.push(resetsWalker.currentNode.textContent);
                const pageText = normalizeText(pageTextParts.join(' '));
                if (!/usage limit resets/i.test(pageText)) return null;
                return (pageText.match(/\buse reset\b/gi) || []).length;
            };

            result.availableResets = countAvailableResets();
            const hasExplicitZeroResets = /usage limit resets[\s\S]*\bavailable\s+0\b/i.test(bodyTextNow());
            for (let i = 0; i < 20 && result.availableResets === 0 && !hasExplicitZeroResets; i++) {
                await sleep(250);
                result.availableResets = countAvailableResets();
            }
            if (result.availableResets !== null) logs.push(`Available resets: ${result.availableResets}`);
            result.resets = describeResets(Array.from(document.querySelectorAll('button,[role="button"]'))
                .filter(el => /^use reset$/i.test(normalizeText(el.textContent))));

            const readCredits = async () => {
                try {
                    const session = await (await fetch('/api/auth/session')).json();
                    if (!session.accessToken) return 'no access token';
                    const headers = { Authorization: `Bearer ${session.accessToken}` };
                    if (session.account?.id) headers['ChatGPT-Account-Id'] = session.account.id;
                    const response = await fetch('/backend-api/wham/usage', { headers });
                    if (!response.ok) return `HTTP ${response.status}`;
                    const limit = (await response.json()).spend_control?.individual_limit;
                    if (limit?.unit !== 'credit') return 'no credit limit';
                    const used = Number(limit.used);
                    const creditLimit = Number(limit.limit);
                    if (!Number.isFinite(used) || !Number.isFinite(creditLimit) || creditLimit <= 0) return 'no usable credit limit';
                    result.creditsUsed = used;
                    result.creditsLimit = creditLimit;
                    return 'ok';
                } catch (e) {
                    return 'error: ' + e.message;
                }
            };
            const creditsStatus = await readCredits();
            logs.push(`Credits: ${creditsStatus}`);

            const emailMatch = bodyText.match(/[a-z0-9._%+-]+@[a-z0-9.-]+\.[a-z]{2,}/i);
            if (emailMatch) result.email = emailMatch[0];
            const planMatch = bodyText.match(/\b(Plus|Pro|Team|Enterprise|Business|Free)\b/);
            if (planMatch) result.planName = planMatch[0];

            const headingDiagnostics = Array.from(document.querySelectorAll('h1,h2,h3,h4'))
                .map(h => normalizeText(h.textContent)).filter(Boolean).slice(0, 40);
            const progressbars = Array.from(document.querySelectorAll('[role="progressbar"]'));

            result.debug = JSON.stringify({
                percentage: result.percentage,
                weeklyPercentage: result.weeklyPercentage,
                resetTime: result.resetTime,
                weeklyResetTime: result.weeklyResetTime,
                email: result.email,
                planName: result.planName,
                availableResets: result.availableResets,
                resets: result.resets,
                creditsUsed: result.creditsUsed,
                creditsLimit: result.creditsLimit,
                sawLoadError,
                pageSettled: pageSettled(),
                progressbarCount: progressbars.length,
                headings: headingDiagnostics,
                valueTokens,
                bodyTextSnippet: bodyText.substring(0, 3000),
                logs,
                url: location.href
            }, null, 2);

            result.success = result.percentage !== null || result.weeklyPercentage !== null || result.email !== null;
            if (!result.success) {
                result.error = sawLoadError
                    ? 'Codex reported it could not load usage right now. Will retry automatically.'
                    : 'No Codex usage parsed yet. See valueTokens/bodyTextSnippet in debug.';
            }
        } catch (e) {
            const msg = e && typeof e === 'object' && 'message' in e ? e.message : String(e);
            const stack = e && typeof e === 'object' && 'stack' in e ? e.stack : '';
            result.error = 'Script error: ' + msg;
            if (stack) result.debug += '\nException: ' + stack;
        }

        return result;
        """;

    public const string Cursor = """
        const result = {
            success: false,
            percentage: null,
            resetTime: null,
            weeklyPercentage: null,
            weeklyResetTime: null,
            sonnetWeeklyPercentage: null,
            sonnetWeeklyResetTime: null,
            designWeeklyPercentage: null,
            designWeeklyResetTime: null,
            sonnetWeeklyLabel: null,
            designWeeklyLabel: null,
            email: null,
            orgName: null,
            planName: null,
            availableResets: null,
            resets: [],
            creditsUsed: null,
            creditsLimit: null,
            onDemandUsed: null,
            error: null,
            debug: ''
        };

        const sleep = (ms) => new Promise(r => setTimeout(r, ms));
        const logs = [];
        const normalizeText = (v) => (v || '').replace(/\s+/g, ' ').trim();
        const roundPct = (v) => {
            const n = Number(v);
            return v === null || v === undefined || !Number.isFinite(n) ? null : Math.round(n);
        };
        const centsToDollars = (v) => {
            if (v === null || v === undefined) return null;
            const n = Number(v);
            return Number.isFinite(n) ? n / 100 : null;
        };

        const monthNames = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
        const formatReset = (value) => {
            if (value === null || value === undefined || value === '') return null;
            const date = new Date(typeof value === 'string' && /^\d+$/.test(value) ? Number(value) : value);
            if (isNaN(date.getTime())) return null;
            let hour = date.getHours();
            const ampm = hour >= 12 ? 'PM' : 'AM';
            hour = hour % 12 || 12;
            const minute = String(date.getMinutes()).padStart(2, '0');
            return `Resets ${monthNames[date.getMonth()]} ${date.getDate()}, ${date.getFullYear()} ${hour}:${minute} ${ampm}`;
        };

        const planDisplayName = (membershipType) => {
            if (!membershipType) return null;
            return String(membershipType).replace(/_/g, ' ').replace(/\b\w/g, c => c.toUpperCase());
        };

        const readUsageSummary = async () => {
            try {
                const response = await fetch('/api/usage-summary', { credentials: 'include', headers: { Accept: 'application/json' } });
                if (response.status === 401 || response.status === 403) return { status: 'unauthenticated' };
                if (!response.ok) return { status: `HTTP ${response.status}` };
                return { status: 'ok', data: await response.json() };
            } catch (e) {
                return { status: 'error: ' + e.message };
            }
        };

        const applySummary = (data) => {
            const plan = data?.individualUsage?.plan;
            if (!plan) return false;
            const reset = formatReset(data.billingCycleEnd);
            result.percentage = roundPct(plan.totalPercentUsed);
            if (result.percentage === null) {
                const used = Number(plan.used);
                const limit = Number(plan.limit);
                if (limit > 0 && Number.isFinite(used)) result.percentage = Math.round(used / limit * 100);
            }
            result.resetTime = reset;
            result.weeklyPercentage = roundPct(plan.apiPercentUsed);
            result.weeklyResetTime = reset;
            result.sonnetWeeklyPercentage = roundPct(plan.autoPercentUsed);
            result.sonnetWeeklyResetTime = reset;
            if (result.sonnetWeeklyPercentage !== null) result.sonnetWeeklyLabel = 'Cursor Models';
            result.planName = planDisplayName(data.membershipType);
            result.onDemandUsed = centsToDollars(data?.individualUsage?.onDemand?.used);
            return result.percentage !== null || result.weeklyPercentage !== null || result.sonnetWeeklyPercentage !== null;
        };

        const findPoolPercentage = (labelPattern) => {
            const labels = Array.from(document.querySelectorAll('span,p,div,h1,h2,h3,h4'))
                .filter(el => labelPattern.test(normalizeText(el.textContent)));
            for (const label of labels) {
                for (let container = label.parentElement; container && container !== document.body; container = container.parentElement) {
                    const text = normalizeText(container.textContent);
                    if (text.length > 300) break;
                    const match = text.match(/(\d+(?:\.\d+)?)\s*%\s*used/i) || text.match(/(\d+(?:\.\d+)?)\s*%/);
                    if (match) return Math.round(Number(match[1]));
                }
            }
            return null;
        };

        try {
            const summary = await readUsageSummary();
            logs.push(`usage-summary: ${summary.status}`);

            if (summary.status === 'unauthenticated') {
                result.error = 'Click the sign-in icon next to Cursor to log in.';
            } else if (!(summary.data && applySummary(summary.data))) {
                for (let i = 0; i < 40; i++) {
                    result.sonnetWeeklyPercentage = findPoolPercentage(/cursor models/i);
                    result.weeklyPercentage = findPoolPercentage(/other models/i);
                    if (result.sonnetWeeklyPercentage !== null || result.weeklyPercentage !== null) break;
                    await sleep(250);
                }
                if (result.sonnetWeeklyPercentage !== null) result.sonnetWeeklyLabel = 'Cursor Models';
                logs.push(`DOM fallback: Cursor Models=${result.sonnetWeeklyPercentage}, Other Models=${result.weeklyPercentage}`);
            }

            const bodyText = normalizeText(document.body?.innerText || document.body?.textContent || '');
            const emailMatch = bodyText.match(/[a-z0-9._%+-]+@[a-z0-9.-]+\.[a-z]{2,}/i);
            if (emailMatch) result.email = emailMatch[0];
            if (!result.planName) {
                const planMatch = bodyText.match(/\b(Pro Plus|Pro\+|Ultra|Enterprise|Teams|Pro|Hobby|Free)\b/);
                if (planMatch) result.planName = planMatch[1];
            }

            result.debug = JSON.stringify({
                percentage: result.percentage,
                weeklyPercentage: result.weeklyPercentage,
                sonnetWeeklyPercentage: result.sonnetWeeklyPercentage,
                resetTime: result.resetTime,
                planName: result.planName,
                email: result.email,
                onDemandUsed: result.onDemandUsed,
                summaryStatus: summary.status,
                logs,
                bodyTextSnippet: bodyText.substring(0, 2000),
                url: location.href
            }, null, 2);

            result.success = result.percentage !== null || result.weeklyPercentage !== null || result.sonnetWeeklyPercentage !== null;
            if (!result.success && !result.error) {
                result.error = 'No Cursor usage parsed yet. See bodyTextSnippet in debug.';
            }
        } catch (e) {
            const msg = e && typeof e === 'object' && 'message' in e ? e.message : String(e);
            const stack = e && typeof e === 'object' && 'stack' in e ? e.stack : '';
            result.error = 'Script error: ' + msg;
            if (stack) result.debug += '\nException: ' + stack;
        }

        return result;
        """;

    public const string Gemini = """
        const result = {
            success: false,
            percentage: null,
            resetTime: null,
            weeklyPercentage: null,
            weeklyResetTime: null,
            sonnetWeeklyPercentage: null,
            sonnetWeeklyResetTime: null,
            designWeeklyPercentage: null,
            designWeeklyResetTime: null,
            sonnetWeeklyLabel: null,
            designWeeklyLabel: null,
            email: null,
            orgName: null,
            planName: null,
            availableResets: null,
            resets: [],
            creditsUsed: null,
            creditsLimit: null,
            error: 'Run agy in your terminal to sign in.',
            debug: JSON.stringify({ source: 'geminiWebFallback', url: location.href })
        };
        return result;
        """;
}
