namespace CherryForge.Core.Text;

// One [Section] and its key = value lines.
// Keys can repeat (CNS controllers often have several "trigger1" lines), so every line is kept in order,
// and the quick lookups use the first value for a key.
public sealed class IniSection
{
    private readonly List<KeyValuePair<string, string>> _entries = new();
    private readonly Dictionary<string, string> _firstValues = new(StringComparer.OrdinalIgnoreCase);

    public string Name { get; }
    public IReadOnlyList<KeyValuePair<string, string>> Entries => _entries;

    public IniSection(string name) => Name = name;

    internal void Add(string key, string value)
    {
        _entries.Add(new KeyValuePair<string, string>(key, value));
        _firstValues.TryAdd(key, value);
    }

    public bool Has(string key) => _firstValues.ContainsKey(key);

    public string? Get(string key) => _firstValues.TryGetValue(key, out var value) ? value : null;

    public string GetText(string key, string fallback = "")
    {
        var value = Get(key);
        return value == null ? fallback : MugenText.Unquote(value);
    }

    public float GetFloat(string key, float fallback) =>
        MugenText.TryParseFloat(FirstPart(Get(key)), out float value) ? value : fallback;

    public int GetInt(string key, int fallback) =>
        MugenText.TryParseInt(FirstPart(Get(key)), out int value) ? value : fallback;

    public float[] GetFloats(string key, int count, float fallback) =>
        MugenText.ParseFloats(Get(key), count, fallback);

    public bool GetBool(string key, bool fallback) =>
        Has(key) ? GetInt(key, 0) != 0 : fallback;

    // "Statedef 200" -> 200, "State 200, Hit" -> 200
    public int? NumberInName()
    {
        var parts = Name.Split(new[] { ' ', ',', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 1 && MugenText.TryParseInt(parts[1], out int number) ? number : null;
    }

    public bool NameStartsWith(string prefix) =>
        Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);

    private static string? FirstPart(string? value) => value?.Split(',')[0];
}
