using System.Text;
using System.Text.Json.Nodes;
using CherryForge.Core.Characters;

namespace CherryForge.Core.Editing;

// Writes fighter.json back out in the same layout the importer uses: anything short enough sits on
// one line (a frame, a box list, a sprite), and only the big things get broken up.
// A plain indented writer puts every number of every box on its own line, which turns a fighter
// into tens of thousands of lines nobody can read.
public static class CompactJson
{
    private const int LineWidth = 110;

    public static string Write(JsonNode? node)
    {
        var text = new StringBuilder();
        Write(text, node, indent: 0, used: 0);
        return text.ToString();
    }

    // used = how much of this line is already taken by the key in front of the value
    private static void Write(StringBuilder text, JsonNode? node, int indent, int used)
    {
        var inline = Inline(node);
        bool container = node is JsonObject or JsonArray;
        if (!container || indent + used + inline.Length <= LineWidth || IsEmpty(node))
        {
            text.Append(inline);
            return;
        }

        var pad = new string(' ', indent + 2);

        if (node is JsonObject obj)
        {
            text.Append("{\n");
            int i = 0;
            foreach (var (key, value) in obj)
            {
                var name = JsonText.Quote(key) + ": ";
                text.Append(pad).Append(name);
                Write(text, value, indent + 2, name.Length);
                if (++i < obj.Count)
                    text.Append(',');
                text.Append('\n');
            }
            text.Append(' ', indent).Append('}');
        }
        else if (node is JsonArray array)
        {
            text.Append("[\n");
            for (int i = 0; i < array.Count; i++)
            {
                text.Append(pad);
                Write(text, array[i], indent + 2, 0);
                if (i < array.Count - 1)
                    text.Append(',');
                text.Append('\n');
            }
            text.Append(' ', indent).Append(']');
        }
    }

    private static bool IsEmpty(JsonNode? node) =>
        node is JsonObject { Count: 0 } or JsonArray { Count: 0 };

    private static string Inline(JsonNode? node) => node switch
    {
        null => "null",
        JsonObject { Count: 0 } => "{}",
        JsonObject obj => "{ " + string.Join(", ", obj.Select(p => JsonText.Quote(p.Key) + ": " + Inline(p.Value))) + " }",
        JsonArray array => "[" + string.Join(", ", array.Select(Inline)) + "]",
        JsonValue value when value.TryGetValue<string>(out var s) => JsonText.Quote(s),
        _ => node.ToJsonString()
    };
}
