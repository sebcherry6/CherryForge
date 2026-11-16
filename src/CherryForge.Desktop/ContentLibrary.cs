namespace CherryForge.Desktop;

// Finds the content folder (characters, stages, fonts, sounds).
// The build copies it next to the exe; when that's missing we look in the current folder too.
public sealed class ContentLibrary
{
    public string Root { get; }

    private ContentLibrary(string root) => Root = root;

    public static ContentLibrary Find()
    {
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "content"),
            Path.Combine(Directory.GetCurrentDirectory(), "content")
        };

        var root = candidates.FirstOrDefault(Directory.Exists)
            ?? throw new DirectoryNotFoundException(
                "Can't find the content folder. It should be copied next to the exe when you build.");

        return new ContentLibrary(root);
    }

    public string FontPath(string name) => Path.Combine(Root, "fonts", name);

    public string SoundFolder => Path.Combine(Root, "sounds");

    // every .def in content/stages, in name order
    public IReadOnlyList<string> StagePaths() =>
        Directory.GetFiles(Path.Combine(Root, "stages"), "*.def")
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();

    // one .def per character folder - the one named after the folder, e.g. chars/kfm/kfm.def
    public IReadOnlyList<string> CharacterPaths()
    {
        var chars = Path.Combine(Root, "chars");
        if (!Directory.Exists(chars))
            return Array.Empty<string>();

        return Directory.GetDirectories(chars)
            .Select(folder => Path.Combine(folder, Path.GetFileName(folder) + ".def"))
            .Where(File.Exists)
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
