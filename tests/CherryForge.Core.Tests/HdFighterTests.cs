using System.Globalization;
using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Numerics;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Tests;

// Hand-drawn fighters are drawn much bigger than classic 320x240 ones. A fighter that says
// "localSize": [1280, 960] writes every distance, speed and box in its own (4x bigger) pixels,
// and the fight scales them back down. So the same fighter made at either size has to fight
// exactly the same, tick for tick.
public class HdFighterTests
{
    // the same fighter at a given size. Numbers are chosen so they survive the x4 and /4 exactly.
    private static Character MakeFighter(int width)
    {
        float k = width / 320f;
        string N(float value) => (value * k).ToString(CultureInfo.InvariantCulture);
        string Box(int l, int t, int r, int b) => $"[{N(l)}, {N(t)}, {N(r)}, {N(b)}]";

        var folder = Path.Combine(Path.GetTempPath(), $"cherryforge-hd-{width}-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "fighter.json"), $$"""
            {
              "name": "Scale Test",
              "localSize": [{{width}}, {{width * 3 / 4}}],
              "stats": {
                "groundBack": {{N(16)}}, "groundFront": {{N(16)}}, "height": {{N(64)}},
                "walkForward": {{N(2.5f)}}, "walkBack": {{N(-2.25f)}},
                "runForward": {{N(4.5f)}}, "runBack": [{{N(-4.5f)}}, {{N(-3.75f)}}],
                "jumpUp": {{N(-8.5f)}}, "jumpForward": {{N(2.5f)}}, "jumpBack": {{N(-2.5f)}},
                "gravity": {{N(0.5f)}}, "standFriction": 0.75, "crouchFriction": 0.75
              },
              "sprites": [ { "name": "body", "file": "sprites/body.png", "axis": [{{N(20)}}, {{N(90)}}] } ],
              "animations": {
                "stand": { "hurt": [{{Box(-16, -80, 16, 0)}}], "frames": [ { "sprite": "body", "ticks": 10 } ] },
                "punch": {
                  "hurt": [{{Box(-16, -80, 16, 0)}}],
                  "frames": [
                    { "sprite": "body", "ticks": 3 },
                    { "sprite": "body", "ticks": 6, "hit": [{{Box(10, -60, 50, -40)}}] },
                    { "sprite": "body", "ticks": 6 }
                  ]
                }
              },
              "moves": {
                "stand-x": {
                  "animation": "punch", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                  "steps": [ { "frame": 2, "move": [{{N(4)}}, null] } ],
                  "hits": [ { "frame": 2, "damage": 40, "guard": "MA", "pause": [8, 8], "hitTime": 14, "slideTime": 10,
                              "groundVelocity": [{{N(-4)}}, 0], "airVelocity": [{{N(-2)}}, {{N(-3)}}] } ]
                }
              }
            }
            """);

        return Character.Load(Path.Combine(folder, "fighter.json"));
    }

    [Fact]
    public void An_hd_fighter_is_scaled_to_stage_units()
    {
        Assert.Equal(Fix.One, new Fighter(MakeFighter(320), 1, 1).Scale);
        Assert.Equal(Fix.One / 4, new Fighter(MakeFighter(1280), 1, 1).Scale);
    }

    [Fact]
    public void Its_boxes_land_in_the_same_place()
    {
        var classic = new Fighter(MakeFighter(320), 1, 1);
        var hd = new Fighter(MakeFighter(1280), 1, 1);
        classic.ResetForRound(Fix.Zero, 1, playIntro: false);
        hd.ResetForRound(Fix.Zero, 1, playIntro: false);

        Assert.Equal(classic.HurtBoxes(), hd.HurtBoxes());
        Assert.Equal(new BoxF(-16, -80, 16, 0), Assert.Single(hd.HurtBoxes()));
    }

    [Fact]
    public void The_same_fighter_at_both_sizes_fights_exactly_the_same()
    {
        var classic = new Match(new StageDefinition(), new Fighter(MakeFighter(320), 1, 1), new Fighter(MakeFighter(320), 2, 2));
        var hd = new Match(new StageDefinition(), new Fighter(MakeFighter(1280), 1, 1), new Fighter(MakeFighter(1280), 2, 2));

        // walk in, punch, get hit back, walk away - P2 blocks some of it
        for (int tick = 0; tick < 900; tick++)
        {
            var p1 = (tick % 120) switch
            {
                < 40 => InputButtons.Right,
                40 => InputButtons.X,
                < 90 => InputButtons.None,
                _ => InputButtons.Left
            };
            var p2 = (tick % 200) < 60 ? InputButtons.Right : (tick % 200) == 100 ? InputButtons.X : InputButtons.None;

            classic.Tick(new FighterInput(p1), new FighterInput(p2));
            hd.Tick(new FighterInput(p1), new FighterInput(p2));

            Assert.True(classic.Checksum() == hd.Checksum(), $"the two sizes went different ways on tick {tick}");
        }
    }
}
