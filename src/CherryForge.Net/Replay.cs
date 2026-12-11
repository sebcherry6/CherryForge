using System.Buffers.Binary;
using System.Text.Json;
using CherryForge.Core.Fight;

namespace CherryForge.Net;

// A fight saved to watch again. Fights are deterministic, so a replay is just who fought where and both
// players' inputs for every frame - played back through a fresh Match it comes out exactly the same.
// Saved as JSON (the inputs packed into base64, four bytes a frame), a few KB a fight.
public sealed class Replay
{
    // bump when a change to the fight would make old replays play out differently
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;
    public DateTimeOffset When { get; set; } = DateTimeOffset.Now;
    public string Mode { get; set; } = "";
    public string P1 { get; set; } = "";       // fighter ids
    public string P2 { get; set; } = "";
    public int P1Palette { get; set; } = 1;
    public int P2Palette { get; set; } = 1;
    public bool P1Simple { get; set; }
    public bool P2Simple { get; set; }
    public string? P1Name { get; set; }
    public string? P2Name { get; set; }
    public string Arena { get; set; } = "";
    public int Winner { get; set; }            // 0 = nobody (yet), 1 or 2
    public string Inputs { get; set; } = "";

    public int FrameCount => Inputs.Length == 0 ? 0 : Convert.FromBase64String(Inputs).Length / 4;

    public (InputButtons P1, InputButtons P2)[] Frames()
    {
        var data = Convert.FromBase64String(Inputs);
        var frames = new (InputButtons, InputButtons)[data.Length / 4];
        for (int i = 0; i < frames.Length; i++)
            frames[i] = ((InputButtons)BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(i * 4)),
                         (InputButtons)BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(i * 4 + 2)));
        return frames;
    }

    public void SetFrames(IReadOnlyList<(InputButtons P1, InputButtons P2)> frames)
    {
        var data = new byte[frames.Count * 4];
        for (int i = 0; i < frames.Count; i++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(i * 4), (ushort)frames[i].P1);
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(i * 4 + 2), (ushort)frames[i].P2);
        }
        Inputs = Convert.ToBase64String(data);
    }

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    // the newest are kept; past this many the oldest go
    public const int MostKept = 50;

    public string Save(string folder)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, $"{When:yyyyMMdd-HHmmss}-{P1}-vs-{P2}.cfreplay");
        File.WriteAllText(path, JsonSerializer.Serialize(this, Json));
        foreach (var old in Directory.GetFiles(folder, "*.cfreplay").OrderByDescending(File.GetLastWriteTimeUtc).Skip(MostKept))
        {
            try
            {
                File.Delete(old);
            }
            catch (IOException)
            {
            }
        }
        return path;
    }

    public static Replay? Load(string path)
    {
        try
        {
            return JsonSerializer.Deserialize<Replay>(File.ReadAllText(path), Json);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or FormatException)
        {
            return null;
        }
    }

    // newest first
    public static IReadOnlyList<(string Path, Replay Replay)> List(string folder)
    {
        if (!Directory.Exists(folder))
            return Array.Empty<(string, Replay)>();
        return Directory.GetFiles(folder, "*.cfreplay")
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .Select(p => (p, Load(p)))
            .Where(x => x.Item2 != null)
            .Select(x => (x.p, x.Item2!))
            .ToList();
    }
}

// Collects both players' inputs as a fight goes, frame by frame
public sealed class ReplayRecorder
{
    // about 25 minutes of fight - nothing real gets near it, it just stops a stuck fight growing forever
    private const int MostFrames = 60 * 60 * 25;

    private readonly List<(InputButtons, InputButtons)> _frames = new();

    public int Count => _frames.Count;

    public void Add(InputButtons p1, InputButtons p2)
    {
        if (_frames.Count < MostFrames)
            _frames.Add((p1, p2));
    }

    public Replay Finish(Replay details)
    {
        details.SetFrames(_frames);
        return details;
    }
}
