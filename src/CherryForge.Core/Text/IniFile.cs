namespace CherryForge.Core.Text;

// MUGEN's text files (character DEF, CNS, CMD, stage DEF) are all INI-style:
// [Section] headers, key = value lines and ; comments.
// Sections repeat a lot (every [State ...] in a CNS), so they're kept as a list in file order.
public sealed class IniFile
{
    public IReadOnlyList<IniSection> Sections { get; }

    private IniFile(List<IniSection> sections) => Sections = sections;

    public static IniFile Load(string path) => Parse(File.ReadAllText(path));

    public static IniFile Parse(string text)
    {
        var sections = new List<IniSection>();
        IniSection? current = null;

        foreach (var rawLine in text.TrimStart('﻿').Split('\n'))
        {
            var line = MugenText.StripComment(rawLine).Trim();
            if (line.Length == 0)
                continue;

            if (line[0] == '[')
            {
                int close = line.IndexOf(']');
                var name = (close > 0 ? line[1..close] : line[1..]).Trim();
                current = new IniSection(name);
                sections.Add(current);
                continue;
            }

            // anything that isn't key = value (AIR frame lines, Clsn headers...) is ignored here,
            // the AIR reader has its own parser for those
            int equals = line.IndexOf('=');
            if (current == null || equals <= 0)
                continue;

            current.Add(line[..equals].Trim(), line[(equals + 1)..].Trim());
        }

        return new IniFile(sections);
    }

    public IniSection? Find(string name) =>
        Sections.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    // returns an empty section rather than null, so optional groups can be read without null checks
    public IniSection FindOrEmpty(string name) => Find(name) ?? new IniSection(name);
}
