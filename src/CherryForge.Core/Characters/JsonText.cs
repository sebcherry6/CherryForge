using System.Text.Encodings.Web;
using System.Text.Json;

namespace CherryForge.Core.Characters;

// Writes JSON strings for fighter.json the way a person would type them.
// The default encoder escapes characters like + and ' (so "x+y" became "x+y"),
// which is valid but horrible to read in a file you're meant to edit by hand.
internal static class JsonText
{
    private static readonly JsonSerializerOptions Readable = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string Quote(string text) => JsonSerializer.Serialize(text, Readable);
}
