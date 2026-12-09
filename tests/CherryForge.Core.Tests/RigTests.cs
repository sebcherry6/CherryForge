using System.Buffers.Binary;
using System.Text.Json;

namespace CherryForge.Core.Tests;

// The fighters' painted rigs and recorded poses in art/fighters (see tools/rig.py). The game never reads
// these - tools/bake_fighter.py does - so these tests are what catches a rig.json typo or a poses.json
// that's fallen out of step with fighter.json before the next bake goes wrong.
public class RigTests
{
    private const int FrameSize = 600;

    // every slot a rig draws, back to front - the same list as ORDER in tools/rig.py
    private static readonly string[] Slots =
    {
        "b_upper_arm", "b_forearm", "b_hand", "b_thigh", "b_shin", "b_foot",
        "torso", "pelvis", "head",
        "f_thigh", "f_shin", "f_foot",
        "f_upper_arm", "f_forearm", "weapon", "f_hand"
    };

    private static string ArtPath(params string[] parts) =>
        Path.Combine(new[] { AppContext.BaseDirectory, "art", "fighters" }.Concat(parts).ToArray());

    // only folders with a fighter.json - the build output can keep leftovers of fighters that were removed
    public static IEnumerable<object[]> Fighters =>
        Directory.GetDirectories(TestContent.PathTo("fighters"))
            .Where(f => File.Exists(Path.Combine(f, "fighter.json")))
            .Select(f => new object[] { Path.GetFileName(f) });

    public static IEnumerable<object[]> Rigs =>
        Directory.Exists(ArtPath())
            ? Directory.GetDirectories(ArtPath()).Where(f => File.Exists(Path.Combine(f, "rig.json")))
                .Select(f => new object[] { Path.GetFileName(f) })
            : Enumerable.Empty<object[]>();

    private static JsonElement Read(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        return document.RootElement.Clone();
    }

    private static JsonElement FighterJson(string id) => Read(TestContent.PathTo("fighters", id, "fighter.json"));

    private static HashSet<string> SpriteNames(JsonElement fighter) =>
        fighter.GetProperty("sprites").EnumerateArray().Select(s => s.GetProperty("name").GetString()!).ToHashSet();

    // a PNG's width and height straight from its header
    private static (int Width, int Height) PngSize(string path)
    {
        var header = new byte[24];
        using (var file = File.OpenRead(path))
            file.ReadExactly(header);
        return (BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16)), BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20)));
    }

    // ---- poses.json ----------------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(Fighters))]
    public void Every_fighter_has_their_poses_recorded(string id)
    {
        var path = ArtPath(id, "poses.json");
        Assert.True(File.Exists(path), $"{id} has no art/fighters/{id}/poses.json - run their make_*_greybox.py");

        var poses = Read(path);
        foreach (var bone in new[] { "thigh", "shin", "torso", "upper_arm", "forearm", "head" })
            Assert.True(poses.GetProperty("body").GetProperty(bone).GetSingle() > 0, $"{id}: body has no {bone}");
    }

    [Theory]
    [MemberData(nameof(Fighters))]
    public void Every_posed_sprite_is_in_the_fighter_and_every_body_frame_is_posed(string id)
    {
        var fighter = FighterJson(id);
        var sprites = SpriteNames(fighter);
        var posed = Read(ArtPath(id, "poses.json")).GetProperty("sprites").EnumerateObject().ToDictionary(p => p.Name, p => p.Value);

        foreach (var (name, entry) in posed)
        {
            Assert.True(sprites.Contains(name), $"{id}: poses.json has '{name}', fighter.json doesn't");
            Assert.True(entry.GetProperty("pose").TryGetProperty("t", out _), $"{id}: '{name}' has no torso angle");
        }

        // anything with a hurt box is the fighter's own body, so it has to be repaintable from a pose;
        // only effects (projectiles and the like, no hurt boxes) are allowed to be missing
        foreach (var animation in fighter.GetProperty("animations").EnumerateObject())
        {
            foreach (var frame in animation.Value.GetProperty("frames").EnumerateArray())
            {
                bool body = frame.TryGetProperty("hurt", out var hurt) && hurt.GetArrayLength() > 0;
                var sprite = frame.GetProperty("sprite").GetString()!;
                if (body)
                    Assert.True(posed.ContainsKey(sprite), $"{id}: '{sprite}' ({animation.Name}) has no pose in poses.json");
            }
        }
    }

    // ---- rig.json ------------------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(Fighters))]
    public void Every_fighter_has_a_rig(string id)
    {
        // nobody's a greybox any more - a fighter without parts would bake back to the mannequin
        Assert.True(File.Exists(ArtPath(id, "rig.json")), $"{id} has no art/fighters/{id}/rig.json");
    }

    [Theory]
    [MemberData(nameof(Rigs))]
    public void Every_rig_has_impact_versions_of_the_hands_and_feet(string id)
    {
        var rig = Read(ArtPath(id, "rig.json"));
        Assert.True(rig.TryGetProperty("impact", out var impact), $"{id}'s rig has no impact parts");
        Assert.True(impact.TryGetProperty("hand", out _) || (impact.TryGetProperty("f_hand", out _) && impact.TryGetProperty("b_hand", out _)),
            $"{id}: no impact part for the hands");
        Assert.True(impact.TryGetProperty("foot", out _) || (impact.TryGetProperty("f_foot", out _) && impact.TryGetProperty("b_foot", out _)),
            $"{id}: no impact part for the feet");
    }

    [Theory]
    [MemberData(nameof(Rigs))]
    public void Every_part_is_there_and_pinned_inside_its_picture(string id)
    {
        var rig = Read(ArtPath(id, "rig.json"));
        Assert.True(rig.GetProperty("pixelsPerUnit").GetSingle() > 0);

        foreach (var part in rig.GetProperty("parts").EnumerateObject())
        {
            var file = ArtPath(id, part.Value.GetProperty("file").GetString()!);
            Assert.True(File.Exists(file), $"{id}: part '{part.Name}' - {file} isn't there");
            var (width, height) = PngSize(file);

            foreach (var point in new[] { "pivot", "tip" })
            {
                if (!part.Value.TryGetProperty(point, out var xy))
                {
                    Assert.True(point == "tip", $"{id}: part '{part.Name}' has no pivot");
                    continue;
                }
                float x = xy[0].GetSingle(), y = xy[1].GetSingle();
                Assert.True(x >= 0 && x <= width && y >= 0 && y <= height,
                    $"{id}: part '{part.Name}' {point} ({x}, {y}) is outside its {width}x{height} picture");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Rigs))]
    public void Every_slot_has_something_to_draw(string id)
    {
        var parts = Read(ArtPath(id, "rig.json")).GetProperty("parts").EnumerateObject().Select(p => p.Name).ToHashSet();
        var poses = Read(ArtPath(id, "poses.json"));
        bool armed = poses.GetProperty("body").GetProperty("weapon").GetSingle() > 0;

        foreach (var slot in Slots)
        {
            if (slot == "weapon" && !armed)
                continue;
            bool found = parts.Contains(slot) || (slot.Length > 2 && slot[1] == '_' && parts.Contains(slot[2..]));
            Assert.True(found, $"{id}: nothing to draw on '{slot}' - add a part called '{slot}' or '{slot[2..]}'");
        }
    }

    [Theory]
    [MemberData(nameof(Rigs))]
    public void Swaps_and_impacts_name_real_slots_parts_and_sprites(string id)
    {
        var rig = Read(ArtPath(id, "rig.json"));
        var parts = rig.GetProperty("parts").EnumerateObject().Select(p => p.Name).ToHashSet();
        var sprites = SpriteNames(FighterJson(id));

        if (rig.TryGetProperty("impact", out var impact))
        {
            foreach (var entry in impact.EnumerateObject())
                Assert.True(parts.Contains(entry.Value.GetString()!), $"{id}: impact '{entry.Name}' uses a part that isn't there");
        }

        if (rig.TryGetProperty("swaps", out var swaps))
        {
            foreach (var sprite in swaps.EnumerateObject())
            {
                Assert.True(sprites.Contains(sprite.Name), $"{id}: swap for '{sprite.Name}', which isn't one of their sprites");
                foreach (var swap in sprite.Value.EnumerateObject())
                {
                    Assert.Contains(swap.Name, Slots);
                    var part = swap.Value.ValueKind == JsonValueKind.String ? swap.Value.GetString()! : "";
                    Assert.True(part.Length == 0 || parts.Contains(part), $"{id}: swap on '{sprite.Name}' uses '{part}', which isn't a part");
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Rigs))]
    public void Hand_drawn_frames_replace_real_sprites_at_the_right_size(string id)
    {
        var folder = ArtPath(id, "frames");
        if (!Directory.Exists(folder))
            return;

        var sprites = SpriteNames(FighterJson(id));
        foreach (var file in Directory.GetFiles(folder, "*.png"))
        {
            var name = Path.GetFileNameWithoutExtension(file);
            Assert.True(sprites.Contains(name), $"{id}: frames/{name}.png doesn't match any sprite");
            Assert.Equal((FrameSize, FrameSize), PngSize(file));
        }
    }

    [Theory]
    [MemberData(nameof(Rigs))]
    public void A_rigged_fighters_sprites_are_still_full_frames(string id)
    {
        var fighter = FighterJson(id);
        var posed = Read(ArtPath(id, "poses.json")).GetProperty("sprites").EnumerateObject().Select(p => p.Name).ToHashSet();
        foreach (var sprite in fighter.GetProperty("sprites").EnumerateArray())
        {
            if (!posed.Contains(sprite.GetProperty("name").GetString()!))
                continue;
            var file = TestContent.PathTo("fighters", id, sprite.GetProperty("file").GetString()!);
            Assert.Equal((FrameSize, FrameSize), PngSize(file));
        }
    }
}
