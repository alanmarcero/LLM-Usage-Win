using System.Globalization;

namespace LlmUsageWin.Models;

public sealed record ModelPriceEntry(
    string Name,
    string PlatformId,
    string PlatformName,
    string PlatformGlyph,
    double InputPrice,
    double OutputPrice,
    string? Note = null,
    string? CustomId = null)
{
    public string Id => CustomId ?? $"{PlatformId}-{Name}";
    public bool IsLegacy => Note?.StartsWith("Legacy", StringComparison.Ordinal) == true;
}

public enum ModelPriceSortColumn
{
    Name,
    InputPrice,
    OutputPrice
}

public sealed record GroupedModelPricePlatform(
    string PlatformId,
    string PlatformName,
    string PlatformGlyph,
    IReadOnlyList<ModelPriceEntry> Models);

public sealed class ModelPriceCheatSheetPreferences
{
    public const string ShowLegacyKey = "modelPriceCheatSheetShowLegacy";
    private readonly ISettingsStore _store;
    private bool _showLegacy;

    public ModelPriceCheatSheetPreferences(ISettingsStore? store = null)
    {
        _store = store ?? JsonFileSettingsStore.Default;
        _showLegacy = _store.GetBool(ShowLegacyKey) ?? true;
    }

    public bool ShowLegacy
    {
        get => _showLegacy;
        set
        {
            if (_showLegacy == value) return;
            _showLegacy = value;
            _store.SetBool(ShowLegacyKey, value);
        }
    }
}

public static class ModelPriceCatalog
{
    private static readonly CultureInfo UsCulture = CultureInfo.GetCultureInfo("en-US");

    public static IReadOnlyList<(string Id, string Label)> PlatformFilters { get; } =
    [
        ("all", "All"),
        ("claude", "Claude"),
        ("codex", "Codex"),
        ("cursor", "Cursor"),
        ("gemini", "Gemini")
    ];

    public static IReadOnlyList<ModelPriceEntry> Entries { get; } =
    [
        // Claude (Anthropic)
        new("Claude Fable 5.2", "claude", "Claude", "CL", 8.00, 40.00, "Frontier model for demanding reasoning and long-horizon work"),
        new("Claude Fable 5.1", "claude", "Claude", "CL", 10.00, 50.00, "Previous generation frontier model"),
        new("Claude Fable 5", "claude", "Claude", "CL", 10.00, 50.00, "Legacy frontier model"),
        new("Claude Opus 5.5", "claude", "Claude", "CL", 4.00, 20.00, "Latest Opus for agentic coding and knowledge work"),
        new("Claude Opus 5", "claude", "Claude", "CL", 5.00, 25.00, "Previous generation Opus for coding and knowledge work"),
        new("Claude Opus 4.8", "claude", "Claude", "CL", 5.00, 25.00, "Legacy Opus for complex work"),
        new("Claude Opus 4.7", "claude", "Claude", "CL", 5.00, 25.00, "Legacy Opus for complex work"),
        new("Claude Opus 4.6", "claude", "Claude", "CL", 5.00, 25.00, "Legacy Opus for complex work"),
        new("Claude Sonnet 5.5", "claude", "Claude", "CL", 2.00, 10.00, "Latest Sonnet, best mix of speed and intelligence"),
        new("Claude Sonnet 5", "claude", "Claude", "CL", 2.00, 10.00, "Previous generation balanced model"),
        new("Claude Sonnet 4.6", "claude", "Claude", "CL", 3.00, 15.00, "Legacy balanced model"),
        new("Claude Haiku 5.5", "claude", "Claude", "CL", 0.10, 0.50, "Fast model for high-volume tasks · ≤100K ($0.50/$2.50 >100K)"),
        new("Claude Haiku 4.5", "claude", "Claude", "CL", 1.00, 5.00, "Previous generation fast model"),

        // Codex (OpenAI)
        new("GPT-6.3-Astra", "codex", "Codex", "</>", 8.00, 40.00, "Most capable model for complex coding, apps, and research"),
        new("GPT-6.2-Sol", "codex", "Codex", "</>", 2.00, 10.00, "Fast, go-to model for coding and everyday work"),
        new("GPT-6.2-Astra", "codex", "Codex", "</>", 8.00, 40.00, "Previous generation Astra for complex coding and research"),
        new("GPT-6.1 Terra", "codex", "Codex", "</>", 1.00, 5.00, "Efficient model that excels at visual understanding and computer use"),
        new("GPT-6.1-Sol", "codex", "Codex", "</>", 2.00, 10.00, "Previous generation model for coding and everyday work"),
        new("GPT-6-Astra", "codex", "Codex", "</>", 10.00, 50.00, "Previous generation model for complex coding and professional work"),
        new("GPT-6-Sol", "codex", "Codex", "</>", 2.00, 10.00, "Legacy model for coding and everyday work"),
        new("GPT-6-Luna", "codex", "Codex", "</>", 0.10, 0.50, "Fast and affordable model for easier tasks"),
        new("GPT-5.6-Luna", "codex", "Codex", "</>", 0.20, 1.20, "Legacy fast model for simpler tasks"),

        // Cursor
        new("Composer 2.5", "cursor", "Cursor", "CU", 0.50, 2.50, "Cursor coding model for agent work"),
        new("Composer 2.5 (Fast)", "cursor", "Cursor", "CU", 3.00, 15.00, "Faster Cursor coding model"),
        new("Grok 4.7", "cursor", "Cursor", "CU", 2.00, 6.00, "xAI model for coding and general work · 500K ($4/$12)"),
        new("Grok 4.7 (Fast)", "cursor", "Cursor", "CU", 4.00, 12.00, "Faster xAI model · 500K ($6/$18)"),
        new("Grok 4.6", "cursor", "Cursor", "CU", 2.00, 6.00, "Previous generation xAI model"),
        new("Grok 4.5", "cursor", "Cursor", "CU", 2.00, 6.00, "Legacy xAI model"),
        new("Claude Fable 5.2", "cursor", "Cursor", "CU", 8.00, 40.00, "Frontier model for demanding reasoning and long-horizon work"),
        new("Claude Opus 5.5", "cursor", "Cursor", "CU", 4.00, 20.00, "Latest Opus for agentic coding and knowledge work"),
        new("Claude Sonnet 5.5", "cursor", "Cursor", "CU", 2.00, 10.00, "Latest Sonnet, best mix of speed and intelligence"),
        new("Claude Haiku 5.5", "cursor", "Cursor", "CU", 0.10, 0.50, "Fast model for high-volume tasks · ≤100K ($0.50/$2.50 >100K)"),
        new("GPT-6.3 Astra", "cursor", "Cursor", "CU", 8.00, 40.00, "Most capable model for complex coding, apps, and research"),
        new("GPT-6.2 Sol", "cursor", "Cursor", "CU", 2.00, 10.00, "Fast, go-to model for coding and everyday work"),
        new("GPT-6.2 Astra", "cursor", "Cursor", "CU", 8.00, 40.00, "Previous generation Astra for complex coding and research"),
        new("GPT-6.1 Terra", "cursor", "Cursor", "CU", 1.00, 5.00, "Efficient model that excels at visual understanding and computer use"),
        new("GPT-6.1 Sol", "cursor", "Cursor", "CU", 2.00, 10.00, "Previous generation model for coding and everyday work"),
        new("GPT-6 Astra", "cursor", "Cursor", "CU", 10.00, 50.00, "Previous generation model for complex coding and professional work"),
        new("GPT-6 Sol", "cursor", "Cursor", "CU", 2.00, 10.00, "Legacy model for coding and everyday work"),
        new("GPT-6 Luna", "cursor", "Cursor", "CU", 0.10, 0.50, "Fast and affordable model for easier tasks"),
        new("Gemini 4 Neon", "cursor", "Cursor", "CU", 3.00, 15.00, "Frontier model for complex engineering and science"),
        new("Gemini 4 Carbon", "cursor", "Cursor", "CU", 4.00, 20.00, "Strongest reasoning for long-horizon work"),
        new("Gemini Helium", "cursor", "Cursor", "CU", 1.50, 7.50, "Fast, efficient model for high-volume workloads and subagents"),
        new("Gemini 4 Hydrogen", "cursor", "Cursor", "CU", 1.50, 7.50, "Fast model for everyday coding and agents"),
        new("Gemini 3.1 Pro", "cursor", "Cursor", "CU", 2.00, 12.00, "Legacy Pro · ≤200K ($4/$18 >200K)"),
        new("Gemini 3.8 Flash", "cursor", "Cursor", "CU", 0.75, 3.75, "Previous generation Flash for coding and agents · $1.50/$7.50 Jan 1"),
        new("Muse Wonder", "cursor", "Cursor", "CU", 4.00, 20.00, "Meta model"),
        new("Muse Ember 1.1", "cursor", "Cursor", "CU", 0.07, 0.35, "Fast, low-cost Meta model for coding and agentic subtasks"),

        // Gemini (Google AI / Antigravity)
        new("Gemini 4 Neon", "gemini", "Gemini", "✦", 3.00, 15.00, "Frontier model for complex engineering and science · Antigravity"),
        new("Gemini 4 Carbon", "gemini", "Gemini", "✦", 4.00, 20.00, "Strongest reasoning for long-horizon work · Antigravity"),
        new("Gemini Helium", "gemini", "Gemini", "✦", 1.50, 7.50, "Fast, efficient model for high-volume workloads and subagents · Antigravity"),
        new("Gemini 4 Hydrogen", "gemini", "Gemini", "✦", 1.50, 7.50, "Fast model for everyday coding and agents · Antigravity"),
        new("Gemini 3.8 Flash", "gemini", "Gemini", "✦", 0.75, 3.75, "Previous generation Flash for coding and agents · Antigravity · $1.50/$7.50 Jan 1"),
        new("Gemini 3.6 Flash", "gemini", "Gemini", "✦", 0.75, 3.75, "Legacy Flash model · $1.50/$7.50 Jan 1"),
        new("Gemini 3.5 Flash-Lite", "gemini", "Gemini", "✦", 0.30, 2.50, "Fastest low-cost model for high-volume tasks"),
        new("Gemini 3.1 Pro", "gemini", "Gemini", "✦", 2.00, 12.00, "Legacy Pro · ≤200K ($4/$18 >200K)"),
        new("Gemini 3.1 Flash-Lite", "gemini", "Gemini", "✦", 0.25, 1.50, "Legacy Flash-Lite, retiring May 2027"),
        new("Gemini 3 Flash", "gemini", "Gemini", "✦", 0.50, 3.00, "Legacy Flash model"),
        new("Gemini 2.5 Flash-Lite", "gemini", "Gemini", "✦", 0.10, 0.40, "Legacy low-cost model")
    ];

    public static string FormatPrice(double price)
    {
        if (price >= 1.0 || Math.Abs(price * 100 - Math.Round(price * 100)) < 1e-9)
            return price.ToString("$0.00", UsCulture);

        var str = price.ToString("$0.0000", UsCulture);
        while (str.EndsWith('0') && str.Split('.')[1].Length > 2)
            str = str[..^1];
        return str;
    }

    public static IReadOnlyList<ModelPriceEntry> SortModels(
        IEnumerable<ModelPriceEntry> models,
        ModelPriceSortColumn column,
        bool ascending)
    {
        var list = models.ToList();
        list.Sort((lhs, rhs) => column switch
        {
            ModelPriceSortColumn.Name => CompareName(lhs, rhs, ascending),
            ModelPriceSortColumn.InputPrice => CompareInput(lhs, rhs, ascending),
            ModelPriceSortColumn.OutputPrice => CompareOutput(lhs, rhs, ascending),
            _ => 0
        });
        return list;
    }

    private static int CompareName(ModelPriceEntry lhs, ModelPriceEntry rhs, bool ascending)
    {
        var cmp = string.Compare(lhs.Name, rhs.Name, StringComparison.OrdinalIgnoreCase);
        if (cmp != 0) return ascending ? cmp : -cmp;
        return rhs.OutputPrice.CompareTo(lhs.OutputPrice);
    }

    private static int CompareInput(ModelPriceEntry lhs, ModelPriceEntry rhs, bool ascending)
    {
        var cmp = lhs.InputPrice.CompareTo(rhs.InputPrice);
        if (cmp != 0) return ascending ? cmp : -cmp;
        return rhs.OutputPrice.CompareTo(lhs.OutputPrice);
    }

    private static int CompareOutput(ModelPriceEntry lhs, ModelPriceEntry rhs, bool ascending)
    {
        var cmp = lhs.OutputPrice.CompareTo(rhs.OutputPrice);
        if (cmp != 0) return ascending ? cmp : -cmp;
        return rhs.InputPrice.CompareTo(lhs.InputPrice);
    }

    public static IReadOnlyList<GroupedModelPricePlatform> GroupedByPlatform(
        string filter = "",
        bool includeLegacy = true,
        Func<string, (ModelPriceSortColumn Column, bool Ascending)>? sortForGroup = null)
    {
        string[] platformsOrder = ["claude", "codex", "cursor", "gemini"];
        var query = filter.Trim().ToLowerInvariant();

        var filtered = Entries.Where(entry =>
        {
            if (!includeLegacy && entry.IsLegacy) return false;
            if (string.IsNullOrEmpty(query)) return true;
            return entry.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                || entry.PlatformName.Contains(query, StringComparison.OrdinalIgnoreCase)
                || (entry.Note?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false);
        }).ToList();

        var result = new List<GroupedModelPricePlatform>();
        foreach (var pid in platformsOrder)
        {
            var platformModels = filtered.Where(m => m.PlatformId == pid).ToList();
            if (platformModels.Count == 0) continue;

            var sort = sortForGroup?.Invoke(pid) ?? (ModelPriceSortColumn.OutputPrice, true);
            var sorted = SortModels(platformModels, sort.Column, sort.Ascending);
            var first = platformModels[0];
            result.Add(new GroupedModelPricePlatform(pid, first.PlatformName, first.PlatformGlyph, sorted));
        }
        return result;
    }

    public static bool IsCursorNativeModel(ModelPriceEntry entry) =>
        entry.PlatformId == "cursor"
        && (entry.Name.StartsWith("Composer", StringComparison.Ordinal) || entry.Name.StartsWith("Grok", StringComparison.Ordinal));

    public static IReadOnlyList<(string Title, IReadOnlyList<ModelPriceEntry> Models)> CursorPriceSubgroups(
        IEnumerable<ModelPriceEntry> models)
    {
        var list = models.ToList();
        var cursorModels = list.Where(IsCursorNativeModel).ToList();
        var otherModels = list.Where(m => !IsCursorNativeModel(m)).ToList();

        var subgroups = new List<(string, IReadOnlyList<ModelPriceEntry>)>();
        if (cursorModels.Count > 0) subgroups.Add(("Cursor Models", cursorModels));
        if (otherModels.Count > 0) subgroups.Add(("Other Models", otherModels));
        return subgroups;
    }
}
