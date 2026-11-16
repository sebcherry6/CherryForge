using System.Globalization;

namespace CherryForge.Core.Text;

// Small helpers shared by every MUGEN text format (DEF, AIR, CNS, CMD).
public static class MugenText
{
    // ; starts a comment, unless it's inside quotes (names like "Kung Fu Man" can't contain one anyway,
    // but quotes are respected so a value is never cut in half)
    public static string StripComment(string line)
    {
        bool inQuotes = false;
        for (int i = 0; i < line.Length; i++)
        {
            if (line[i] == '"')
                inQuotes = !inQuotes;
            else if (line[i] == ';' && !inQuotes)
                return line[..i];
        }
        return line;
    }

    public static string Unquote(string value)
    {
        value = value.Trim();
        if (value.Length >= 2 && value[0] == '"' && value[^1] == '"')
            return value[1..^1];
        return value;
    }

    // MUGEN numbers always use a dot, so parse with the invariant culture or a UK/EU locale breaks them
    public static bool TryParseFloat(string? text, out float value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;
        return float.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    public static bool TryParseInt(string? text, out int value)
    {
        value = 0;
        if (!TryParseFloat(text, out float number))
            return false;
        value = (int)number;
        return true;
    }

    // "2.4, -8.4" -> [2.4, -8.4]. Missing or unreadable parts get the fallback,
    // which happens a lot - e.g. "jump.back = -2.55" only gives the x part.
    public static float[] ParseFloats(string? text, int count, float fallback)
    {
        var result = new float[count];
        var parts = (text ?? "").Split(',');
        for (int i = 0; i < count; i++)
            result[i] = i < parts.Length && TryParseFloat(parts[i], out float v) ? v : fallback;
        return result;
    }
}
