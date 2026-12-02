using CherryForge.Core.Text;

namespace CherryForge.Core.Stages;

// A stage .def: camera limits, where the fighters start, where the ground is, and the background elements.
// Coordinates are in the stage's local space (320x240 for classic stages). x = 0 is the middle of the stage.
public sealed record StageDefinition
{
    public string DefPath { get; init; } = "";
    public string Name { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public string Author { get; init; } = "";
    public string SpriteFile { get; init; } = "";

    public int LocalWidth { get; init; } = 320;
    public int LocalHeight { get; init; } = 240;

    // pixels from the top of the screen down to the ground
    public float ZOffset { get; init; } = 200;

    public float CameraBoundLeft { get; init; } = -150;
    public float CameraBoundRight { get; init; } = 150;
    public float CameraBoundHigh { get; init; } = -25;
    public float VerticalFollow { get; init; } = 0.2f;

    public float P1StartX { get; init; } = -70;
    public float P2StartX { get; init; } = 70;
    public float LeftBound { get; init; } = -1000;
    public float RightBound { get; init; } = 1000;

    // how close a fighter can get to the edge of the screen
    public float ScreenLeft { get; init; } = 15;
    public float ScreenRight { get; init; } = 15;

    public float ShadowIntensity { get; init; } = 128;
    public float ShadowScaleY { get; init; } = 0.4f;

    public IReadOnlyList<BackgroundElement> Elements { get; init; } = Array.Empty<BackgroundElement>();

    public static StageDefinition Load(string defPath)
    {
        var ini = IniFile.Load(defPath);
        var folder = Path.GetDirectoryName(Path.GetFullPath(defPath))!;
        var info = ini.FindOrEmpty("Info");
        var camera = ini.FindOrEmpty("Camera");
        var players = ini.FindOrEmpty("PlayerInfo");
        var bound = ini.FindOrEmpty("Bound");
        var stageInfo = ini.FindOrEmpty("StageInfo");
        var shadow = ini.FindOrEmpty("Shadow");
        var bgDef = ini.FindOrEmpty("BGdef");
        var localCoord = stageInfo.GetFloats("localcoord", 2, float.NaN);

        // [BG something] sections are the elements, [BGCtrlDef]/[BGCtrl] are controllers (not supported yet)
        var elements = ini.Sections
            .Where(s => s.NameStartsWith("bg ") || s.Name.Equals("bg", StringComparison.OrdinalIgnoreCase))
            .Select(BackgroundElement.FromSection)
            .ToList();

        var name = info.GetText("name", Path.GetFileNameWithoutExtension(defPath));

        return new StageDefinition
        {
            DefPath = Path.GetFullPath(defPath),
            Name = name,
            DisplayName = info.GetText("displayname", name),
            Author = info.GetText("author"),
            SpriteFile = FindSpriteFile(folder, bgDef.GetText("spr")),
            LocalWidth = float.IsNaN(localCoord[0]) ? 320 : (int)localCoord[0],
            LocalHeight = float.IsNaN(localCoord[1]) ? 240 : (int)localCoord[1],
            ZOffset = stageInfo.GetFloat("zoffset", 200),
            CameraBoundLeft = camera.GetFloat("boundleft", -150),
            CameraBoundRight = camera.GetFloat("boundright", 150),
            CameraBoundHigh = camera.GetFloat("boundhigh", -25),
            VerticalFollow = camera.GetFloat("verticalfollow", 0.2f),
            P1StartX = players.GetFloat("p1startx", -70),
            P2StartX = players.GetFloat("p2startx", 70),
            LeftBound = players.GetFloat("leftbound", -1000),
            RightBound = players.GetFloat("rightbound", 1000),
            ScreenLeft = bound.GetFloat("screenleft", 15),
            ScreenRight = bound.GetFloat("screenright", 15),
            ShadowIntensity = shadow.GetFloat("intensity", 128),
            ShadowScaleY = shadow.GetFloat("yscale", 0.4f),
            Elements = elements
        };
    }

    // stage files give the sprite file either next to the .def ("forge-core.sff")
    // or relative to the content folder ("stages/forge-core.sff"), so check both
    private static string FindSpriteFile(string folder, string spr)
    {
        if (spr.Length == 0)
            return "";

        var candidates = new[]
        {
            Path.Combine(folder, spr),
            Path.Combine(folder, "..", spr),
            Path.Combine(folder, Path.GetFileName(spr))
        };
        return Path.GetFullPath(candidates.FirstOrDefault(File.Exists) ?? candidates[0]);
    }
}
