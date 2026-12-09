using System.Text.Json;
using CherryForge.Core.Rigs;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Tests;

// Drawing fighters live: the game's own skeleton and part layout (CherryForge.Core.Rigs) has to land every
// part exactly where tools/rig.py does when it bakes, or a live fighter wouldn't match their hitboxes.
// Fixtures/rig-layout.json is written by tools/export_rig_check.py.
public class LiveRigTests
{
    private static string ArtPath(params string[] parts) =>
        Path.Combine(new[] { AppContext.BaseDirectory, "art", "fighters" }.Concat(parts).ToArray());

    private static readonly Lazy<JsonElement> Fixture = new(() =>
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "rig-layout.json")));
        return document.RootElement.Clone();
    });

    public static IEnumerable<object[]> FixtureFrames =>
        Fixture.Value.EnumerateObject().SelectMany(fighter =>
            fighter.Value.EnumerateObject().Select(sprite => new object[] { fighter.Name, sprite.Name }));

    private static JsonElement Expected(string fighter, string sprite) => Fixture.Value.GetProperty(fighter).GetProperty(sprite);

    [Theory]
    [MemberData(nameof(FixtureFrames))]
    public void The_skeleton_matches_the_tools(string fighter, string sprite)
    {
        var poses = RigPoses.Load(ArtPath(fighter));
        var joints = Skeleton.Of(poses.Sprites[sprite].Pose, poses.Body);

        var expected = Expected(fighter, sprite).GetProperty("joints");
        Assert.Equal(expected.EnumerateObject().Count(), joints.Count);
        foreach (var joint in expected.EnumerateObject())
        {
            Assert.True(joints.ContainsKey(joint.Name), $"{fighter} {sprite}: no {joint.Name}");
            // a tolerance rather than "4 decimal places" - rounding can split two numbers 0.0000003 apart
            Assert.True(Math.Abs(joint.Value[0].GetDouble() - joints[joint.Name].X) < 1e-4, $"{fighter} {sprite}: {joint.Name} x {joints[joint.Name].X}");
            Assert.True(Math.Abs(joint.Value[1].GetDouble() - joints[joint.Name].Y) < 1e-4, $"{fighter} {sprite}: {joint.Name} y {joints[joint.Name].Y}");
        }
    }

    [Theory]
    [MemberData(nameof(FixtureFrames))]
    public void Every_part_lands_where_the_tools_put_it(string fighter, string sprite)
    {
        var rig = RigDefinition.Load(ArtPath(fighter));
        var poses = RigPoses.Load(ArtPath(fighter));
        var expected = Expected(fighter, sprite);
        bool impact = expected.GetProperty("impact").GetBoolean();
        var posed = poses.Sprites[sprite];

        var parts = RigLayout.Layout(rig, poses.Body, posed.Pose, sprite, posed.Active, impact);
        var want = expected.GetProperty("parts").EnumerateArray().ToList();

        Assert.Equal(want.Count, parts.Count);
        for (int i = 0; i < want.Count; i++)
        {
            var w = want[i];
            var got = parts[i];
            var where = $"{fighter} {sprite} part {i} ({got.Slot})";
            Assert.True(w.GetProperty("slot").GetString() == got.Slot, where);
            Assert.True(w.GetProperty("part").GetString() == got.Part.Name, where);
            Assert.True(w.GetProperty("back").GetBoolean() == got.Back, where);
            Assert.True(Math.Abs(w.GetProperty("x").GetDouble() - got.X) < 1e-3, $"{where}: x {got.X}");
            Assert.True(Math.Abs(w.GetProperty("y").GetDouble() - got.Y) < 1e-3, $"{where}: y {got.Y}");
            Assert.True(Math.Abs(w.GetProperty("scale").GetDouble() - got.Scale) < 1e-6, $"{where}: scale {got.Scale}");
            Assert.True(AngleDifference(w.GetProperty("angle").GetDouble(), got.Angle) < 1e-6, $"{where}: angle {got.Angle}");
        }
    }

    [Theory]
    [MemberData(nameof(FixtureFrames))]
    public void The_game_finds_the_same_impact_frames_as_the_tools(string fighter, string sprite)
    {
        var impacts = RigImpacts.From(TestContent.PathTo("fighters", fighter, "fighter.json"));
        Assert.Equal(Expected(fighter, sprite).GetProperty("impact").GetBoolean(), impacts.Contains(sprite));
    }

    [Fact]
    public void Win_poses_and_intros_never_glow()
    {
        var impacts = RigImpacts.From(TestContent.PathTo("fighters", "temper", "fighter.json"));
        Assert.NotEmpty(impacts);
        Assert.DoesNotContain(impacts, s => s.StartsWith("win-") || s.StartsWith("intro-") || s.StartsWith("taunt-"));
    }

    [Fact]
    public void Live_frames_are_the_same_size_and_stand_on_the_same_spot_as_the_baked_ones()
    {
        // the game swaps the baked PNG for the live frame without touching the axis, so they have to agree
        foreach (var folder in Directory.GetDirectories(TestContent.PathTo("fighters")).Where(f => File.Exists(Path.Combine(f, "fighter.json"))))
        {
            var id = Path.GetFileName(folder);
            if (!File.Exists(ArtPath(id, RigPoses.FileName)))
                continue;
            var posed = RigPoses.Load(ArtPath(id)).Sprites.Keys.ToHashSet();
            using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "fighter.json")));
            foreach (var sprite in document.RootElement.GetProperty("sprites").EnumerateArray())
            {
                if (!posed.Contains(sprite.GetProperty("name").GetString()!))
                    continue;
                var axis = sprite.GetProperty("axis");
                Assert.True(axis[0].GetDouble() == RigLayout.AxisX && axis[1].GetDouble() == RigLayout.AxisY,
                    $"{id}: {sprite.GetProperty("name").GetString()} has its feet at ({axis[0]}, {axis[1]})");
            }
        }
    }

    [Fact]
    public void Nobody_lying_on_the_floor_has_a_limb_in_the_air()
    {
        // tools/greybox.py settles a flat body's arms and legs onto the floor - nothing sticks up
        foreach (var folder in Directory.GetDirectories(ArtPath()).Where(f => File.Exists(Path.Combine(f, RigPoses.FileName))))
        {
            var poses = RigPoses.Load(folder);
            foreach (var sprite in new[] { "lie-down-1", "get-up-1" })
            {
                if (!poses.Sprites.TryGetValue(sprite, out var posed))
                    continue;
                var joints = Skeleton.Of(posed.Pose, poses.Body);
                double chest = Math.Max(joints["shoulder"].Y, joints["hip"].Y) + poses.Body.Width["torso"] / 2;
                foreach (var end in new[] { "f_elbow", "f_fist", "b_elbow", "b_fist", "f_knee", "f_foot", "b_knee", "b_foot" })
                    Assert.True(joints[end].Y <= chest + 1, $"{Path.GetFileName(folder)} {sprite}: {end} is up at {joints[end].Y:0.0}");
            }
        }
    }

    // ---- light maps ----------------------------------------------------------------------------

    private static (byte[] Alpha, int Size) Disc(int size = 41)
    {
        var alpha = new byte[size * size];
        double c = size / 2.0, r = size / 2.0 - 3;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                alpha[y * size + x] = (byte)((x + 0.5 - c) * (x + 0.5 - c) + (y + 0.5 - c) * (y + 0.5 - c) <= r * r ? 255 : 0);
        return (alpha, size);
    }

    [Fact]
    public void A_light_from_the_right_lights_the_right_side()
    {
        var (alpha, size) = Disc();
        var fromRight = PartShading.Build(alpha, size, size)[0];

        double left = 0, right = 0;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                if (x < size / 2) left += fromRight[y * size + x];
                if (x > size / 2) right += fromRight[y * size + x];
            }
        }
        Assert.True(right > left * 4, $"right {right}, left {left}");
    }

    [Fact]
    public void Cartoon_light_comes_in_hard_bands()
    {
        var (alpha, size) = Disc();
        var allowed = new[] { 0, 85, 170, 255 };
        foreach (var map in PartShading.Build(alpha, size, size, bands: 3))
            for (int i = 0; i < map.Length; i++)
                if (alpha[i] == 255)
                    Assert.Contains((int)map[i], allowed);
    }

    [Fact]
    public void Every_painted_rig_asks_for_cartoon_light()
    {
        foreach (var folder in Directory.GetDirectories(ArtPath()).Where(f => File.Exists(Path.Combine(f, RigDefinition.FileName))))
            Assert.Equal(3, RigDefinition.Load(folder).LightBands);
    }

    [Fact]
    public void Light_only_lands_on_the_part()
    {
        var (alpha, size) = Disc();
        foreach (var map in PartShading.Build(alpha, size, size))
            for (int i = 0; i < map.Length; i++)
                if (alpha[i] == 0)
                    Assert.Equal(0, map[i]);
    }

    [Fact]
    public void The_middle_of_a_part_is_the_highest()
    {
        var (alpha, size) = Disc();
        var heights = PartShading.Heights(alpha, size, size, out _);
        int middle = size / 2 * size + size / 2;
        Assert.Equal(heights.Max(), heights[middle], 2);
        Assert.Equal(0, heights[0]);
    }

    [Theory]
    [InlineData(0.0, 0, 1, 0.0)]
    [InlineData(Math.PI / 8, 0, 1, 0.5)]
    [InlineData(-Math.PI / 4, 7, 0, 0.0)]
    [InlineData(2 * Math.PI + Math.PI / 4, 1, 2, 0.0)]
    public void Any_angle_picks_the_two_nearest_maps(double angle, int first, int second, double mix)
    {
        var picked = PartShading.Pick(angle);
        Assert.Equal(first, picked.First);
        Assert.Equal(second, picked.Second);
        Assert.Equal(mix, picked.Mix, 6);
    }

    // ---- arena lights --------------------------------------------------------------------------

    public static IEnumerable<object[]> Arenas =>
        Directory.GetDirectories(TestContent.PathTo("arenas"))
            .Where(f => File.Exists(Path.Combine(f, ArenaDefinition.FileName)))
            .Select(f => new object[] { Path.GetFileName(f) });

    [Theory]
    [MemberData(nameof(Arenas))]
    public void Every_arena_lights_its_fighters(string id)
    {
        var arena = ArenaDefinition.Load(TestContent.PathTo("arenas", id));
        Assert.NotEmpty(arena.Lights);
        Assert.All(arena.Lights, light => Assert.InRange(light.Strength, 0.05f, 1.5f));
        // a little darker than full white, or the lights would just wash the fighters out
        Assert.True(arena.Ambient.R < 255 || arena.Ambient.G < 255 || arena.Ambient.B < 255, $"{id} has no ambient colour");
    }

    [Fact]
    public void Lights_are_turned_into_stage_units()
    {
        var arena = ArenaDefinition.Load(TestContent.PathTo("arenas", "forge-floor"));
        var heart = arena.Lights[0];
        // "at": [0, 150] in drawing pixels; a quarter scale, measured up from the floor at 880
        Assert.Equal(0f, heart.X, 3);
        Assert.Equal(150 * 0.25f - 880 * 0.25f, heart.Y, 3);
        Assert.Equal((byte)255, heart.R);
    }

    [Fact]
    public void An_arena_without_lights_leaves_the_fighters_alone()
    {
        var folder = Path.Combine(Path.GetTempPath(), "cherryforge-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, ArenaDefinition.FileName), """{ "size": [1704, 960], "floor": 880 }""");

        var arena = ArenaDefinition.Load(folder);
        Assert.Empty(arena.Lights);
        Assert.Equal(((byte)255, (byte)255, (byte)255), arena.Ambient);
    }

    [Fact]
    public void Flicker_stays_between_dim_and_full_and_is_the_same_every_time()
    {
        var light = new ArenaLight(0, 0, 255, 255, 255, 0.8f, 0, 0.5f);
        for (long tick = 0; tick < 600; tick++)
        {
            float b = ArenaDefinition.Brightness(light, tick, 2);
            Assert.InRange(b, 0.8f * 0.5f - 0.0001f, 0.8f + 0.0001f);
            Assert.Equal(b, ArenaDefinition.Brightness(light, tick, 2));
        }
        Assert.Equal(0.8f, ArenaDefinition.Brightness(light with { Flicker = 0 }, 123));
    }

    private static double AngleDifference(double a, double b)
    {
        double d = (a - b) % (2 * Math.PI);
        if (d < 0)
            d += 2 * Math.PI;
        return Math.Min(d, 2 * Math.PI - d);
    }
}
