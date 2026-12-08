using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Numerics;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Tests;

// CherryForge's own arena format, with The Forge Floor (arena 01) as the real example.
public class ArenaTests
{
    private static readonly ArenaDefinition ForgeFloor = ArenaDefinition.Load(TestContent.PathTo("arenas", "forge-floor", "arena.json"));

    [Fact]
    public void Drawing_pixels_turn_into_stage_units()
    {
        var stage = ForgeFloor.Stage;

        // drawn at 1704x960, four times the 426x240 screen
        Assert.Equal(0.25f, ForgeFloor.Scale, 4);
        Assert.Equal(ArenaDefinition.ScreenWidth, stage.LocalWidth);
        Assert.Equal(220f, stage.ZOffset, 3);
        Assert.Equal(-70f, stage.P1StartX, 3);
        Assert.Equal(70f, stage.P2StartX, 3);
        Assert.Equal(-390f, stage.LeftBound, 3);
        Assert.Equal(200f, stage.CameraBoundRight, 3);
    }

    [Fact]
    public void Every_layer_image_is_there()
    {
        Assert.NotEmpty(ForgeFloor.Layers);
        foreach (var layer in ForgeFloor.Layers)
            Assert.True(File.Exists(layer.Image), $"{layer.Image} is missing");

        Assert.Contains(ForgeFloor.Layers, l => l.Front);
        Assert.Contains(ForgeFloor.Layers, l => l.Additive && l.PulseSpeed > 0);
        Assert.NotEmpty(ForgeFloor.Embers);
    }

    [Fact]
    public void A_fight_on_it_stays_inside_the_arena_and_the_screen()
    {
        var temper = Character.Load(TestContent.PathTo("fighters", "temper", "fighter.json"));
        var stage = ForgeFloor.Stage;
        var match = new Match(stage, new Fighter(temper, 1, 1), new Fighter(TestContent.Grind.Value, 2, 1));
        var cpu1 = new CpuController(21);
        var cpu2 = new CpuController(22);

        for (int tick = 0; tick < 3000 && match.Phase != MatchPhase.MatchOver; tick++)
        {
            match.Tick(cpu1.NextInput(match.P1, match.P2), cpu2.NextInput(match.P2, match.P1));

            foreach (var fighter in new[] { match.P1, match.P2 })
            {
                Assert.InRange(fighter.X.ToFloat(), stage.LeftBound, stage.RightBound);
                Assert.True(Fix.Abs(fighter.X - match.CameraX).ToFloat() <= stage.LocalWidth / 2f, $"off screen on tick {tick}");
            }
        }
    }
}

// Every arena in content/arenas, not just the Forge Floor: they load, their pictures are there, the
// numbers make sense, and a fight on each stays inside it.
public class AllArenasTests
{
    public static IEnumerable<object[]> Arenas =>
        Directory.GetDirectories(TestContent.PathTo("arenas")).Select(folder => new object[] { Path.GetFileName(folder) });

    private static ArenaDefinition Load(string folder) => ArenaDefinition.Load(TestContent.PathTo("arenas", folder, "arena.json"));

    [Fact]
    public void There_are_six_arenas_and_the_forge_floor_comes_first()
    {
        var arenas = Arenas.Select(a => (string)a[0]).ToList();
        Assert.True(arenas.Count >= 6, $"only {arenas.Count} arenas");
        foreach (var expected in new[] { "forge-floor", "cindrex-rooftop", "slag-pits", "sub-level-nine", "the-pit", "old-foundry" })
            Assert.Contains(expected, arenas);

        var ordered = arenas.Select(a => (Folder: a, Arena: Load(a))).OrderBy(a => a.Arena.Order).ToList();
        Assert.Equal("forge-floor", ordered[0].Folder);
        Assert.Equal(ordered.Count, ordered.Select(a => a.Arena.Order).Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(Arenas))]
    public void It_loads_with_every_picture_and_sensible_numbers(string folder)
    {
        var arena = Load(folder);
        var stage = arena.Stage;

        Assert.Equal(0.25f, arena.Scale, 4);
        Assert.False(string.IsNullOrWhiteSpace(stage.DisplayName));
        Assert.NotEmpty(arena.Layers);
        foreach (var layer in arena.Layers)
            Assert.True(File.Exists(layer.Image), $"{folder}: {layer.Image} is missing");
        Assert.Contains(arena.Layers, l => l.Front);
        Assert.Contains(arena.Layers, l => l.Additive);

        // fighters start inside the walls, and the camera never goes further out than the walls
        Assert.InRange(stage.P1StartX, stage.LeftBound, 0);
        Assert.InRange(stage.P2StartX, 0, stage.RightBound);
        Assert.InRange(stage.CameraBoundLeft, stage.LeftBound, 0);
        Assert.InRange(stage.CameraBoundRight, 0, stage.RightBound);

        Assert.NotEmpty(arena.Embers);
        Assert.All(arena.Embers, e => Assert.Contains(e.Kind, EmberSource.Kinds));
    }

    [Theory]
    [InlineData("cindrex-rooftop", "rain")]
    [InlineData("slag-pits", "ash")]
    [InlineData("sub-level-nine", "sparks")]
    [InlineData("the-pit", "dust")]
    [InlineData("old-foundry", "dust")]
    [InlineData("forge-floor", "embers")]
    public void Each_arena_has_its_own_weather(string folder, string kind)
    {
        Assert.Contains(Load(folder).Embers, e => e.Kind == kind);
    }

    [Fact]
    public void An_unknown_particle_kind_falls_back_to_embers()
    {
        var folder = Path.Combine(Path.GetTempPath(), "cherryforge-arena-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            File.WriteAllText(Path.Combine(folder, "arena.json"),
                """{ "size": [1704, 960], "embers": [ { "area": [0, 0, 10, 10], "kind": "confetti" } ] }""");
            Assert.Equal("embers", ArenaDefinition.Load(folder).Embers[0].Kind);
            Assert.Equal(100, ArenaDefinition.Load(folder).Order);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Theory]
    [MemberData(nameof(Arenas))]
    public void A_fight_on_it_stays_inside_the_arena_and_the_screen(string folder)
    {
        var stage = Load(folder).Stage;
        var match = new Match(stage, new Fighter(TestContent.Arc.Value, 1, 1), new Fighter(TestContent.Kiln.Value, 2, 1));
        var cpu1 = CpuController.For(CpuLevel.Hard, 21);
        var cpu2 = CpuController.For(CpuLevel.Hard, 22);

        for (int tick = 0; tick < 2400 && match.Phase != MatchPhase.MatchOver; tick++)
        {
            match.Tick(cpu1.NextInput(match.P1, match.P2), cpu2.NextInput(match.P2, match.P1));
            foreach (var fighter in new[] { match.P1, match.P2 })
            {
                Assert.InRange(fighter.X.ToFloat(), stage.LeftBound, stage.RightBound);
                Assert.True(Fix.Abs(fighter.X - match.CameraX).ToFloat() <= stage.LocalWidth / 2f, $"{folder}: off screen on tick {tick}");
            }
        }
    }
}
