namespace CherryForge.Editor;

// Works out which fighter.json to open.
// It has to be the one in the repo, not the copy the game build puts in bin - edit that and
// your changes vanish on the next build.
public static class FighterFinder
{
    private const string FileName = "fighter.json";

    public static string? Find(string[] args)
    {
        if (args.Length > 0)
        {
            var path = Path.GetFullPath(args[0]);
            if (File.Exists(path))
                return path;
            var inFolder = Path.Combine(path, FileName);
            return File.Exists(inFolder) ? inFolder : null;
        }

        // walk up from where we were started until we find content/fighters
        for (var folder = new DirectoryInfo(Directory.GetCurrentDirectory()); folder != null; folder = folder.Parent)
        {
            var fighters = Path.Combine(folder.FullName, "content", "fighters");
            if (!Directory.Exists(fighters))
                continue;

            return Directory.GetDirectories(fighters)
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .Select(p => Path.Combine(p, FileName))
                .FirstOrDefault(File.Exists);
        }

        return null;
    }
}
