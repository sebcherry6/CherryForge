namespace CherryForge.Desktop.Graphics;

// Breaks text into lines that fit a width, on spaces - for bios and descriptions.
public static class TextWrap
{
    public static IEnumerable<string> Lines(BitmapFont font, string text, float maxWidth, float scale)
    {
        var line = "";
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var longer = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && font.Measure(longer, scale).X > maxWidth)
            {
                yield return line;
                line = word;
            }
            else
            {
                line = longer;
            }
        }
        if (line.Length > 0)
            yield return line;
    }
}
