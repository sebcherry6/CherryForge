using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CherryForge.Core.Air;
using CherryForge.Core.Characters;

namespace CherryForge.Core.Editing;

public sealed record SpriteImage(string Name, string FilePath, int AxisX, int AxisY);

// Clean = the sprite shown instead when gore is off ("" if the frame doesn't have one)
public sealed record FrameInfo(string Sprite, int Ticks, int OffsetX, int OffsetY, bool FlipHorizontal, bool FlipVertical,
    string Clean = "");

// Inherited = the frame has no boxes of its own and uses the ones set on the animation
public sealed record FrameBoxes(IReadOnlyList<ClsnBox> Boxes, bool Inherited);

// A fighter.json opened for editing. The hitbox editor works through this rather than the
// loaded Character, because it has to write the file back without losing anything it doesn't touch:
// moves, specials, stats and the order everything's in all come back out as they went in.
//
// The one thing that doesn't survive is comments - System.Text.Json drops them when it reads the
// file. HasComments says when that's going to happen, and the first save keeps a fighter.json.bak.
public sealed class FighterDocument
{
    // frame keys get written back in this order, whatever order they ended up in
    private static readonly string[] FrameKeyOrder =
    {
        FighterJson.Sprite, FighterJson.Clean, FighterJson.Ticks, FighterJson.Offset, FighterJson.Flip, FighterJson.Hurt, FighterJson.Hit
    };

    private static readonly JsonDocumentOptions ReadOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private JsonObject _root;
    private Dictionary<string, SpriteImage> _sprites;
    private string _savedSnapshot;
    private bool _backedUp;

    public string FilePath { get; }
    public string Folder => Path.GetDirectoryName(FilePath)!;
    public bool HasComments { get; }

    public bool IsDirty { get; private set; }

    private FighterDocument(string filePath, JsonObject root, bool hasComments)
    {
        FilePath = filePath;
        HasComments = hasComments;
        _root = root;
        _sprites = ReadSprites();
        _savedSnapshot = Snapshot();
    }

    // path can be the fighter's folder or its fighter.json
    public static FighterDocument Load(string path)
    {
        var file = Directory.Exists(path) ? Path.Combine(path, NativeCharacterLoader.FileName) : path;
        var text = File.ReadAllText(file);

        var root = JsonNode.Parse(text, documentOptions: ReadOptions) as JsonObject
            ?? throw new InvalidDataException($"{file} should be a JSON object.");

        return new FighterDocument(Path.GetFullPath(file), root, ContainsComments(text));
    }

    public string Name => (_root[FighterJson.DisplayName] ?? _root[FighterJson.Name])?.GetValue<string>() ?? "Fighter";

    // ---- reading -------------------------------------------------------------------

    public IReadOnlyList<string> AnimationNames =>
        Animations?.Select(p => p.Key).ToList() ?? new List<string>();

    public int FrameCount(string animation) => Frames(animation)?.Count ?? 0;

    public int LoopStart(string animation) =>
        Animation(animation)?[FighterJson.LoopStart] is JsonValue v ? ToInt(v) : 0;

    public FrameInfo Frame(string animation, int index)
    {
        var frame = FrameObject(animation, index);
        var offset = frame[FighterJson.Offset] as JsonArray;
        var flip = (frame[FighterJson.Flip]?.GetValue<string>() ?? "").ToUpperInvariant();

        return new FrameInfo(
            frame[FighterJson.Sprite]?.GetValue<string>() ?? "",
            frame[FighterJson.Ticks] is JsonValue ticks ? ToInt(ticks) : 1,
            offset is { Count: > 0 } ? ToInt(offset[0]) : 0,
            offset is { Count: > 1 } ? ToInt(offset[1]) : 0,
            flip.Contains('H'),
            flip.Contains('V'),
            frame[FighterJson.Clean]?.GetValue<string>() ?? "");
    }

    public SpriteImage? Sprite(string name) =>
        _sprites.TryGetValue(name, out var sprite) ? sprite : null;

    public FrameBoxes Boxes(string animation, int index, BoxKind kind)
    {
        var key = KeyFor(kind);
        var frame = FrameObject(animation, index);
        if (frame.ContainsKey(key))
            return new FrameBoxes(ReadBoxes(frame[key]), Inherited: false);

        return new FrameBoxes(ReadBoxes(Animation(animation)![key]), Inherited: true);
    }

    // ---- editing -------------------------------------------------------------------

    // gives the frame its own boxes. An empty list is kept on purpose: it means "no boxes on this frame",
    // which is different from inheriting the animation's.
    public void SetBoxes(string animation, int index, BoxKind kind, IReadOnlyList<ClsnBox> boxes)
    {
        var frame = FrameObject(animation, index);
        frame[KeyFor(kind)] = BoxArray(boxes);
        PutInOrder(frame);
        Changed();
    }

    // drops the frame's own boxes so it goes back to using the animation's
    public void InheritBoxes(string animation, int index, BoxKind kind)
    {
        if (FrameObject(animation, index).Remove(KeyFor(kind)))
            Changed();
    }

    // makes this frame's boxes the animation's default, then tidies up: frames whose own boxes
    // are now the same as the default don't need their copy any more
    public void MakeDefault(string animation, int index, BoxKind kind)
    {
        var key = KeyFor(kind);
        var boxes = Boxes(animation, index, kind).Boxes;
        var anim = Animation(animation)!;

        SetBefore(anim, key, BoxArray(boxes), FighterJson.Frames);

        foreach (var frame in Frames(animation)!.OfType<JsonObject>())
        {
            if (frame.ContainsKey(key) && ReadBoxes(frame[key]).SequenceEqual(boxes))
                frame.Remove(key);
        }
        Changed();
    }

    // ticks = how long the frame shows. -1 holds it forever, 0 isn't allowed.
    public void SetTicks(string animation, int index, int ticks)
    {
        if (ticks == 0 || ticks < -1)
            throw new ArgumentOutOfRangeException(nameof(ticks), "Ticks is -1 (forever) or 1 and up.");

        var frame = FrameObject(animation, index);
        frame[FighterJson.Ticks] = ticks;
        PutInOrder(frame);
        Changed();
    }

    // ---- saving and undo -------------------------------------------------------------

    public string ToJson() => CompactJson.Write(_root) + "\n";

    // keeps the original as fighter.json.bak the first time, in case the editor gets something wrong
    public void Save()
    {
        if (!_backedUp && File.Exists(FilePath))
        {
            File.Copy(FilePath, FilePath + ".bak", overwrite: true);
            _backedUp = true;
        }

        File.WriteAllText(FilePath, ToJson(), new UTF8Encoding(false));
        _savedSnapshot = Snapshot();
        IsDirty = false;
    }

    // the whole document as one string - cheap enough to keep a stack of them for undo
    public string Snapshot() => _root.ToJsonString();

    public void Restore(string snapshot)
    {
        _root = (JsonObject)JsonNode.Parse(snapshot)!;
        _sprites = ReadSprites();
        IsDirty = snapshot != _savedSnapshot;
    }

    // ---- helpers -------------------------------------------------------------------

    private void Changed() => IsDirty = true;

    private JsonObject? Animations => _root[FighterJson.Animations] as JsonObject;

    private JsonObject? Animation(string name) => Animations?[name] as JsonObject;

    private JsonArray? Frames(string animation) => Animation(animation)?[FighterJson.Frames] as JsonArray;

    private JsonObject FrameObject(string animation, int index) =>
        Frames(animation)?[index] as JsonObject
        ?? throw new ArgumentOutOfRangeException(nameof(index), $"\"{animation}\" has no frame {index + 1}.");

    private static string KeyFor(BoxKind kind) => kind == BoxKind.Hurt ? FighterJson.Hurt : FighterJson.Hit;

    private Dictionary<string, SpriteImage> ReadSprites()
    {
        var sprites = new Dictionary<string, SpriteImage>();
        if (_root[FighterJson.Sprites] is not JsonArray list)
            return sprites;

        foreach (var item in list.OfType<JsonObject>())
        {
            var name = item[FighterJson.Name]?.GetValue<string>();
            var file = item[FighterJson.File]?.GetValue<string>();
            if (name == null || file == null)
                continue;

            var axis = item[FighterJson.Axis] as JsonArray;
            sprites[name] = new SpriteImage(name, Path.GetFullPath(Path.Combine(Folder, file)),
                axis is { Count: > 0 } ? ToInt(axis[0]) : 0,
                axis is { Count: > 1 } ? ToInt(axis[1]) : 0);
        }
        return sprites;
    }

    private static List<ClsnBox> ReadBoxes(JsonNode? node)
    {
        var boxes = new List<ClsnBox>();
        if (node is not JsonArray list)
            return boxes;

        foreach (var item in list.OfType<JsonArray>())
        {
            if (item.Count == 4)
                boxes.Add(ClsnBox.FromCorners(ToInt(item[0]), ToInt(item[1]), ToInt(item[2]), ToInt(item[3])));
        }
        return boxes;
    }

    private static JsonArray BoxArray(IEnumerable<ClsnBox> boxes) =>
        new(boxes.Select(b => (JsonNode)new JsonArray(b.Left, b.Top, b.Right, b.Bottom)).ToArray());

    // numbers are written as whole pixels, but a hand-edited file might say 12.0
    // (numbers the editor wrote itself are stored as ints, ones read from the file as JSON numbers,
    // and TryGetValue only converts the second kind - so try int first)
    private static int ToInt(JsonNode? node)
    {
        if (node is not JsonValue value)
            return 0;
        if (value.TryGetValue<int>(out var whole))
            return whole;
        return value.TryGetValue<double>(out var number) ? (int)Math.Round(number) : 0;
    }

    // sprite, ticks, offset, flip, hurt, hit - then anything else in the order it was
    private static void PutInOrder(JsonObject frame)
    {
        var entries = frame.ToList();
        frame.Clear();

        foreach (var key in FrameKeyOrder)
        {
            var entry = entries.FirstOrDefault(e => e.Key == key);
            if (entry.Key != null)
                frame[key] = entry.Value;
        }
        foreach (var entry in entries.Where(e => !FrameKeyOrder.Contains(e.Key)))
            frame[entry.Key] = entry.Value;
    }

    // sets a key and makes sure it sits in front of another one (the default boxes go above the frames)
    private static void SetBefore(JsonObject obj, string key, JsonNode value, string beforeKey)
    {
        obj.Remove(key);
        var entries = obj.ToList();
        obj.Clear();

        bool placed = false;
        foreach (var entry in entries)
        {
            if (entry.Key == beforeKey && !placed)
            {
                obj[key] = value;
                placed = true;
            }
            obj[entry.Key] = entry.Value;
        }
        if (!placed)
            obj[key] = value;
    }

    private static bool ContainsComments(string text)
    {
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(text),
            new JsonReaderOptions { CommentHandling = JsonCommentHandling.Allow, AllowTrailingCommas = true });

        try
        {
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.Comment)
                    return true;
            }
        }
        catch (JsonException)
        {
            // a broken file fails properly in Load - here it just means "no comments found"
        }
        return false;
    }
}
