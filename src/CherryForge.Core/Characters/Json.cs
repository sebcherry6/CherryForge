using System.Text.Json;

namespace CherryForge.Core.Characters;

// Small forgiving readers for fighter.json - a missing key gives the fallback instead of an exception,
// so a half-finished fighter still loads.
internal static class Json
{
    public static string Text(JsonElement element, string property, string fallback) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? fallback
            : fallback;

    public static float Float(JsonElement element, string property, float fallback) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Number
            ? value.GetSingle()
            : fallback;

    public static bool Bool(JsonElement element, string property, bool fallback) =>
        element.TryGetProperty(property, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : fallback;

    // [x, y] -> two floats, missing parts get the fallback
    public static float[] Floats(JsonElement element, string property, int count, float fallback)
    {
        var result = Enumerable.Repeat(fallback, count).ToArray();
        if (!element.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.Array)
            return result;

        int i = 0;
        foreach (var item in value.EnumerateArray())
        {
            if (i >= count)
                break;
            if (item.ValueKind == JsonValueKind.Number)
                result[i] = item.GetSingle();
            i++;
        }
        return result;
    }

    // [x, y] where either can be null ("leave it alone") - null if the key isn't there at all
    public static float?[]? OptionalFloats(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.Array)
            return null;

        var result = new float?[2];
        int i = 0;
        foreach (var item in value.EnumerateArray())
        {
            if (i >= 2)
                break;
            result[i++] = item.ValueKind == JsonValueKind.Number ? item.GetSingle() : null;
        }
        return result;
    }

    public static IEnumerable<JsonElement> Array(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray()
            : Enumerable.Empty<JsonElement>();
}
