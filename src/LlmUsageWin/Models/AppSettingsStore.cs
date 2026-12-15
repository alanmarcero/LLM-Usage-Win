using System.IO;
using System.Text.Json;

namespace LlmUsageWin.Models;

/// <summary>
/// Key-value persistence abstraction (analogous to macOS UserDefaults) so settings
/// and cached snapshots can be cleanly tested in memory.
/// </summary>
public interface ISettingsStore
{
    string? GetString(string key);
    void SetString(string key, string? value);

    int? GetInt(string key);
    void SetInt(string key, int value);

    bool? GetBool(string key);
    void SetBool(string key, bool value);

    string[]? GetStringArray(string key);
    void SetStringArray(string key, IEnumerable<string> values);

    T? GetJson<T>(string key);
    void SetJson<T>(string key, T value);

    void Remove(string key);
}

public sealed class JsonFileSettingsStore : ISettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly object _lock = new();
    private readonly string _filePath;
    private Dictionary<string, JsonElement> _values = new(StringComparer.Ordinal);

    public static JsonFileSettingsStore Default { get; } = new(GetDefaultFilePath());

    public static string AppDataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LLM-Usage-Win");

    public static string GetDefaultFilePath() => Path.Combine(AppDataDirectory, "settings.json");

    public JsonFileSettingsStore(string filePath)
    {
        _filePath = filePath;
        LoadFromDisk();
    }

    public string? GetString(string key)
    {
        lock (_lock)
        {
            if (_values.TryGetValue(key, out var el) && el.ValueKind == JsonValueKind.String)
                return el.GetString();
            return null;
        }
    }

    public void SetString(string key, string? value)
    {
        lock (_lock)
        {
            if (value is null)
                _values.Remove(key);
            else
                _values[key] = JsonSerializer.SerializeToElement(value, JsonOptions);
            SaveToDisk();
        }
    }

    public int? GetInt(string key)
    {
        lock (_lock)
        {
            if (_values.TryGetValue(key, out var el) && el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var val))
                return val;
            return null;
        }
    }

    public void SetInt(string key, int value)
    {
        lock (_lock)
        {
            _values[key] = JsonSerializer.SerializeToElement(value, JsonOptions);
            SaveToDisk();
        }
    }

    public bool? GetBool(string key)
    {
        lock (_lock)
        {
            if (_values.TryGetValue(key, out var el) && (el.ValueKind == JsonValueKind.True || el.ValueKind == JsonValueKind.False))
                return el.GetBoolean();
            return null;
        }
    }

    public void SetBool(string key, bool value)
    {
        lock (_lock)
        {
            _values[key] = JsonSerializer.SerializeToElement(value, JsonOptions);
            SaveToDisk();
        }
    }

    public string[]? GetStringArray(string key)
    {
        lock (_lock)
        {
            if (_values.TryGetValue(key, out var el) && el.ValueKind == JsonValueKind.Array)
            {
                return el.EnumerateArray()
                    .Where(item => item.ValueKind == JsonValueKind.String)
                    .Select(item => item.GetString()!)
                    .ToArray();
            }
            return null;
        }
    }

    public void SetStringArray(string key, IEnumerable<string> values)
    {
        lock (_lock)
        {
            _values[key] = JsonSerializer.SerializeToElement(values.ToArray(), JsonOptions);
            SaveToDisk();
        }
    }

    public T? GetJson<T>(string key)
    {
        lock (_lock)
        {
            if (!_values.TryGetValue(key, out var el))
                return default;
            try
            {
                return el.Deserialize<T>(JsonOptions);
            }
            catch
            {
                return default;
            }
        }
    }

    public void SetJson<T>(string key, T value)
    {
        lock (_lock)
        {
            _values[key] = JsonSerializer.SerializeToElement(value, JsonOptions);
            SaveToDisk();
        }
    }

    public void Remove(string key)
    {
        lock (_lock)
        {
            if (_values.Remove(key))
                SaveToDisk();
        }
    }

    private void LoadFromDisk()
    {
        lock (_lock)
        {
            try
            {
                if (!File.Exists(_filePath))
                    return;
                var json = File.ReadAllText(_filePath);
                var loaded = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json, JsonOptions);
                if (loaded is not null)
                    _values = new Dictionary<string, JsonElement>(loaded, StringComparer.Ordinal);
            }
            catch
            {
                _values = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            }
        }
    }

    private void SaveToDisk()
    {
        try
        {
            var dir = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            var tmpPath = _filePath + ".tmp";
            var json = JsonSerializer.Serialize(_values, JsonOptions);
            File.WriteAllText(tmpPath, json);
            File.Move(tmpPath, _filePath, overwrite: true);
        }
        catch
        {
            // Ignore transient file lock errors during shutdown/concurrent writes.
        }
    }
}

public sealed class InMemorySettingsStore : ISettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly Dictionary<string, JsonElement> _values = new(StringComparer.Ordinal);

    public string? GetString(string key) =>
        _values.TryGetValue(key, out var el) && el.ValueKind == JsonValueKind.String ? el.GetString() : null;

    public void SetString(string key, string? value)
    {
        if (value is null) _values.Remove(key);
        else _values[key] = JsonSerializer.SerializeToElement(value, JsonOptions);
    }

    public int? GetInt(string key) =>
        _values.TryGetValue(key, out var el) && el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var v) ? v : null;

    public void SetInt(string key, int value) =>
        _values[key] = JsonSerializer.SerializeToElement(value, JsonOptions);

    public bool? GetBool(string key) =>
        _values.TryGetValue(key, out var el) && (el.ValueKind == JsonValueKind.True || el.ValueKind == JsonValueKind.False) ? el.GetBoolean() : null;

    public void SetBool(string key, bool value) =>
        _values[key] = JsonSerializer.SerializeToElement(value, JsonOptions);

    public string[]? GetStringArray(string key)
    {
        if (_values.TryGetValue(key, out var el) && el.ValueKind == JsonValueKind.Array)
            return el.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).ToArray();
        return null;
    }

    public void SetStringArray(string key, IEnumerable<string> values) =>
        _values[key] = JsonSerializer.SerializeToElement(values.ToArray(), JsonOptions);

    public T? GetJson<T>(string key)
    {
        if (!_values.TryGetValue(key, out var el)) return default;
        try { return el.Deserialize<T>(JsonOptions); } catch { return default; }
    }

    public void SetJson<T>(string key, T value) =>
        _values[key] = JsonSerializer.SerializeToElement(value, JsonOptions);

    public void Remove(string key) => _values.Remove(key);
}
