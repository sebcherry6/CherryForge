using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Import;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Tests;

// Phase 1's gate for the character format: Kung Fu Man converted to fighter.json + PNGs
// has to play exactly like the MUGEN original, tick for tick.
public class NativeFormatTests
{
    private static readonly string KfmDef = TestContent.PathTo("chars", "kfm", "kfm.def");
    private static readonly Character Mugen = Character.Load(KfmDef);

    // import once and share it between the tests - it writes a few hundred PNGs
    private static readonly Lazy<(string Folder, Character Fighter)> Native = new(() =>
    {
        var folder = Path.Combine(Path.GetTempPath(), "cherryforge-kfm-" + Guid.NewGuid().ToString("N"));
        MugenImporter.Import(KfmDef, folder);
        return (folder, Character.Load(Path.Combine(folder, NativeCharacterLoader.FileName)));
    });

    [Fact]
    public void Importer_writes_fighter_json_and_a_png_for_every_sprite_used()
    {
        var (folder, fighter) = Native.Value;

        Assert.True(File.Exists(Path.Combine(folder, "fighter.json")));
        Assert.NotEmpty(Directory.GetFiles(Path.Combine(folder, "sprites"), "*.png"));
        Assert.IsType<ImageSpriteSet>(fighter.Sprites);
        Assert.IsType<ImageSprite>(fighter.Sprites.Find(0, 0));
    }

    [Fact]
    public void Converted_fighter_has_the_same_stats_animations_and_moves()
    {
        var native = Native.Value.Fighter;

        Assert.Equal(Mugen.DisplayName, native.DisplayName);
        Assert.Equal(Mugen.Constants, native.Constants);
        Assert.Equal(Mugen.Animations.Keys.OrderBy(k => k), native.Animations.Keys.OrderBy(k => k));
        Assert.Equal(Mugen.States.Keys.OrderBy(k => k), native.States.Keys.OrderBy(k => k));
        Assert.Equal(Mugen.SpecialMoves.Select(m => m.StateNumber), native.SpecialMoves.Select(m => m.StateNumber));
    }

    [Fact]
    public void Hits_and_steps_survive_the_round_trip()
    {
        var native = Native.Value.Fighter;

        foreach (var (number, state) in Mugen.States)
        {
            Assert.Equal(state.HitDefs, native.States[number].HitDefs);
            Assert.Equal(state.Steps, native.States[number].Steps);
            Assert.Equal(state.Anim, native.States[number].Anim);
        }
    }

    [Fact]
    public void Converted_fighter_plays_exactly_like_the_original()
    {
        var native = Native.Value.Fighter;
        var original = new Match(new StageDefinition(), new Fighter(Mugen, 1, 1), new Fighter(Mugen, 2, 2));
        var converted = new Match(new StageDefinition(), new Fighter(native, 1, 1), new Fighter(native, 2, 2));
        var cpu1 = new CpuController(5) { BlockChance = 0.3f };
        var cpu2 = new CpuController(6) { BlockChance = 0.3f };

        // the CPUs read the original match, and both matches get exactly the same inputs
        for (int tick = 0; tick < 3000; tick++)
        {
            var p1 = cpu1.NextInput(original.P1, original.P2);
            var p2 = cpu2.NextInput(original.P2, original.P1);
            original.Tick(p1, p2);
            converted.Tick(p1, p2);

            Assert.True(original.Checksum() == converted.Checksum(), $"the fights went different ways on tick {tick}");
        }
    }

    [Fact]
    public void A_hand_written_fighter_loads_with_named_moves()
    {
        var folder = Path.Combine(Path.GetTempPath(), "cherryforge-hand-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "fighter.json"), """
            {
              "name": "Test Fighter",
              // comments are allowed, handy while drawing a new fighter
              "sprites": [
                { "name": "idle-1", "file": "sprites/idle-1.png", "axis": [20, 90] }
              ],
              "animations": {
                "stand": { "frames": [ { "sprite": "idle-1", "ticks": 8, "hurt": [[-15, -85, 15, 0]] } ] },
                "iron-breaker": { "frames": [ { "sprite": "idle-1", "ticks": 4, "hit": [[10, -60, 70, -40]] } ] }
              },
              "moves": {
                "iron-breaker": {
                  "animation": "iron-breaker",
                  "stance": "stand",
                  "hits": [ { "frame": 1, "damage": 90, "height": "high", "strength": "hard", "knockdown": true } ]
                }
              },
              "specials": [
                { "name": "Iron Breaker", "move": "iron-breaker", "inputs": [ { "command": "D, DF, F, x" } ] }
              ]
            }
            """);

        var fighter = Character.Load(Path.Combine(folder, "fighter.json"));

        // "stand" is a standard name, so it's animation 0; the custom ones get free numbers
        Assert.NotNull(fighter.FindAnimation(0));
        var move = fighter.States[StandardNames.FirstFreeMove];
        Assert.Equal(StandardNames.FirstFreeAnimation, move.Anim);
        Assert.Equal(90, move.HitDefs[0].Damage);
        Assert.True(move.HitDefs[0].Fall);

        var special = Assert.Single(fighter.SpecialMoves);
        Assert.Equal(StandardNames.FirstFreeMove, special.StateNumber);
    }
}
