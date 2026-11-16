using CherryForge.Core.Text;

namespace CherryForge.Core.Characters;

// A character's .def file - its name and which files make it up. All paths are full paths.
public sealed record CharacterDefinition(
    string DefPath,
    string Name,
    string DisplayName,
    string Author,
    string SpriteFile,
    string AnimationFile,
    string? CommandFile,
    IReadOnlyList<string> StateFiles,
    int LocalWidth,
    int LocalHeight)
{
    public static CharacterDefinition Load(string defPath)
    {
        var ini = IniFile.Load(defPath);
        var folder = Path.GetDirectoryName(Path.GetFullPath(defPath))!;
        var info = ini.FindOrEmpty("Info");
        var files = ini.FindOrEmpty("Files");

        string? Resolve(string key)
        {
            var fileName = files.GetText(key);
            return fileName.Length == 0 ? null : Path.Combine(folder, fileName);
        }

        // constants usually live in "cns", states in "st" and "st0".."st9" - often the same file.
        // "stcommon" (common1.cns) is part of the MUGEN install, not the character, so it's skipped.
        var stateFiles = new[] { "cns", "st" }
            .Concat(Enumerable.Range(0, 10).Select(i => $"st{i}"))
            .Select(Resolve)
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var name = info.GetText("name", Path.GetFileNameWithoutExtension(defPath));
        var localCoord = info.GetFloats("localcoord", 2, float.NaN);

        return new CharacterDefinition(
            Path.GetFullPath(defPath),
            name,
            info.GetText("displayname", name),
            info.GetText("author"),
            Resolve("sprite") ?? throw new InvalidDataException($"{defPath} has no sprite file."),
            Resolve("anim") ?? throw new InvalidDataException($"{defPath} has no anim file."),
            Resolve("cmd"),
            stateFiles,
            float.IsNaN(localCoord[0]) ? 320 : (int)localCoord[0],
            float.IsNaN(localCoord[1]) ? 240 : (int)localCoord[1]);
    }
}
