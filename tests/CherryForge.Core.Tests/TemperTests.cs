using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Numerics;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Tests;

// Temper's greybox - the stand-in fighter his hand-drawn frames replace one at a time.
// These keep him loadable and playable while the art goes in.
public class TemperTests
{
    private static readonly string TemperFile = TestContent.PathTo("fighters", "temper", "fighter.json");
    private static readonly Character Temper = Character.Load(TemperFile);
    private static readonly Character Kfm = Character.Load(TestContent.PathTo("chars", "kfm", "kfm.def"));

    [Fact]
    public void Every_frame_he_uses_has_a_png()
    {
        var sprites = Assert.IsType<ImageSpriteSet>(Temper.Sprites);

        foreach (var animation in Temper.Animations.Values)
        {
            foreach (var frame in animation.Frames.Where(f => f.Group >= 0))
            {
                var sprite = Assert.IsType<ImageSprite>(sprites.Find(frame.Group, frame.Number));
                Assert.True(File.Exists(sprite.FilePath), $"{sprite.FilePath} is missing");
            }
        }
    }

    [Fact]
    public void He_is_drawn_at_hd_size()
    {
        Assert.Equal(1280, Temper.LocalWidth);
        Assert.Equal(Fix.One / 4, new Fighter(Temper, 1, 1).Scale);
    }

    [Fact]
    public void He_has_every_standard_animation()
    {
        foreach (var (name, number) in StandardNames.Animations)
            Assert.True(Temper.FindAnimation(number) != null, $"Temper has no \"{name}\" animation");
    }

    [Fact]
    public void His_specials_need_the_right_amount_of_meter()
    {
        int MoveFor(string name) => Assert.Single(Temper.SpecialMoves, m => m.CommandName == name).RequiredPower;

        Assert.Equal(3000, MoveFor("Protocol Breach"));
        Assert.Equal(1000, MoveFor("White Heat"));
        Assert.Equal(0, MoveFor("Breaker"));
    }

    [Fact]
    public void He_fights_kung_fu_man_the_same_way_every_time()
    {
        Match NewMatch() => new(new StageDefinition(), new Fighter(Temper, 1, 1), new Fighter(Kfm, 2, 1));
        var first = NewMatch();
        var second = NewMatch();
        var cpu1 = new CpuController(3) { BlockChance = 0.3f };
        var cpu2 = new CpuController(4) { BlockChance = 0.3f };

        for (int tick = 0; tick < 2000; tick++)
        {
            var p1 = cpu1.NextInput(first.P1, first.P2);
            var p2 = cpu2.NextInput(first.P2, first.P1);
            first.Tick(p1, p2);
            second.Tick(p1, p2);
            Assert.True(first.Checksum() == second.Checksum(), $"the fights went different ways on tick {tick}");
        }

        // they actually fought
        Assert.True(first.P1.Life < first.P1.MaxLife || first.P2.Life < first.P2.MaxLife || first.RoundNumber > 1);
    }
}

// Frames can have a toned-down "clean" sprite for players who switch gore off.
public class CleanSpriteTests
{
    [Fact]
    public void A_frame_can_name_its_clean_version()
    {
        var folder = Path.Combine(Path.GetTempPath(), "cherryforge-clean-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "fighter.json"), """
            {
              "name": "Clean Test",
              "sprites": [
                { "name": "finish", "file": "sprites/finish.png", "axis": [20, 90] },
                { "name": "finish-clean", "file": "sprites/finish-clean.png", "axis": [20, 90] }
              ],
              "animations": {
                "stand": { "frames": [ { "sprite": "finish", "clean": "finish-clean", "ticks": 8 }, { "sprite": "finish", "ticks": 8 } ] }
              }
            }
            """);

        var stand = Character.Load(Path.Combine(folder, "fighter.json")).FindAnimation(0)!;

        Assert.Equal(1, stand.Frames[0].CleanSprite);
        Assert.Equal(-1, stand.Frames[1].CleanSprite);
    }
}
