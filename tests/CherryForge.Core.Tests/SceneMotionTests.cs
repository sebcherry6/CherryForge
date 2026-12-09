using CherryForge.Core.Stages;

namespace CherryForge.Core.Tests;

// The moving parts of the 3D arenas: spinning, swinging, bobbing and scrolling textures.
public class SceneMotionTests
{
    private static ArenaScene Scene(string shapes, string materials = """ "m": { "tile": 64 } """)
    {
        var folder = Path.Combine(Path.GetTempPath(), "cherryforge-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, ArenaDefinition.FileName),
            $$"""{ "size": [1704, 960], "scene": { "materials": { {{materials}} }, "shapes": [ {{shapes}} ] } }""");
        return ArenaDefinition.Load(folder).Scene!;
    }

    [Fact]
    public void A_shape_with_nothing_set_stands_still()
    {
        var shape = Scene("""{ "box": [0, 0, -400, 100, 100, 100], "material": "m" }""").Shapes[0];
        Assert.False(shape.Moves);
        Assert.Equal((0f, 0f, 0f), shape.Motion(12.5f));
    }

    [Fact]
    public void Spin_turns_at_a_steady_rate()
    {
        var shape = Scene("""{ "box": [0, 0, -400, 100, 10, 100], "material": "m", "spin": 90 }""").Shapes[0];
        Assert.True(shape.Moves);
        Assert.Equal(0f, shape.Motion(0).Spin, 3);
        Assert.Equal(180f, shape.Motion(2).Spin, 3);
    }

    [Fact]
    public void A_gem_turns_on_its_own_unless_told_not_to()
    {
        var scene = Scene("""
            { "diamond": [0, 400, -800, 40], "material": "m" },
            { "diamond": [0, 400, -800, 40], "material": "m", "spin": 0 }
            """);
        Assert.True(scene.Shapes[0].Spin > 0);
        Assert.False(scene.Shapes[1].Moves);
    }

    [Fact]
    public void Swing_rocks_both_ways_and_comes_back()
    {
        var shape = Scene("""{ "cylinder": [0, 400, -400, 10, 600], "material": "m", "swing": [8, 4] }""").Shapes[0];
        Assert.Equal(0f, shape.Motion(0).Swing, 3);
        Assert.Equal(8f, shape.Motion(1).Swing, 3);   // a quarter of the way through: furthest one way
        Assert.Equal(-8f, shape.Motion(3).Swing, 3);  // three quarters: furthest the other
        Assert.Equal(0f, shape.Motion(4).Swing, 3);   // and back where it started
    }

    [Fact]
    public void Bob_is_in_stage_units_and_phase_starts_it_late()
    {
        var scene = Scene("""
            { "box": [0, 0, -400, 100, 100, 10], "material": "m", "bob": [40, 2] },
            { "box": [0, 0, -400, 100, 100, 10], "material": "m", "bob": [40, 2], "phase": 0.5 }
            """);
        Assert.Equal(10f, scene.Shapes[0].Motion(0.5f).Rise, 3); // 40 drawing pixels = 10 stage units
        Assert.Equal(10f, scene.Shapes[1].Motion(0).Rise, 3);
    }

    [Fact]
    public void A_shape_swings_from_its_top_or_from_where_it_hangs()
    {
        var scene = Scene("""
            { "cylinder": [0, 800, -400, 10, 600], "material": "m", "swing": [5, 3] },
            { "diamond": [0, 780, -400, 20], "material": "m", "spin": 0, "swing": [5, 3], "from": 1400 }
            """);
        Assert.Equal(350f, scene.Shapes[0].Top, 3);  // (800 + 600) / 4
        Assert.Equal(350f, scene.Shapes[1].Top, 3);  // hung from the same point, so they move together
    }

    [Fact]
    public void A_material_can_scroll()
    {
        var scene = Scene("""{ "plane": [0, 0, -400, 100, 100], "material": "m" }""",
            """ "m": { "tile": 64, "scroll": [0.25, -0.5] }, "still": { "tile": 64 } """);
        Assert.Equal((0.25f, -0.5f), scene.Materials["m"].Scroll);
        Assert.Equal((0f, 0f), scene.Materials["still"].Scroll);
    }
}
