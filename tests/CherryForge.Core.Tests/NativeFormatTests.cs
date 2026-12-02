using CherryForge.Core.Characters;

namespace CherryForge.Core.Tests;

// fighter.json written by hand: names instead of numbers, comments allowed.
public class NativeFormatTests
{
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
