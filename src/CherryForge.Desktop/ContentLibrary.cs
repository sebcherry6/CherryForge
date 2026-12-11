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
    public string MusicFolder => Path.Combine(Root, "music");

    public string RosterFile => Path.Combine(Root, "roster.json");

    public string StoryFile => Path.Combine(Root, "story", "story.json");

    public string SurvivalFile => Path.Combine(Root, "survival", "survival.json");

    public string CreditsFile => Path.Combine(Root, "credits.json");

    public string FightersFolder => Path.Combine(Root, "fighters");

    // art/fighters, copied next to content/ by the build: the fighters' rigs, drawn live in a fight
    public string RigsFolder => Path.Combine(Path.GetDirectoryName(Root) ?? Root, "art", "fighters");

    // CherryForge arenas: content/arenas/<name>/arena.json, in name order
    public IReadOnlyList<string> ArenaPaths() =>
        FolderFiles("arenas", folder => Path.Combine(folder, "arena.json")).ToList();

    // every .def in content/stages, in name order
    public IReadOnlyList<string> StagePaths() =>
        Directory.GetFiles(Path.Combine(Root, "stages"), "*.def")
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();

    // every fighter: content/fighters/<name>/fighter.json, in name order
    public IReadOnlyList<string> CharacterPaths() =>
        FolderFiles("fighters", folder => Path.Combine(folder, NativeFighterFile)).ToList();

    private const string NativeFighterFile = "fighter.json";

    private IEnumerable<string> FolderFiles(string subfolder, Func<string, string> fileIn)
    {
        var path = Path.Combine(Root, subfolder);
        if (!Directory.Exists(path))
            return Array.Empty<string>();

        return Directory.GetDirectories(path)
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .Select(fileIn)
            .Where(File.Exists);
    }
}
