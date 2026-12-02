using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Tests;

// Buffs (Overdrive), counter stances (Redline) and the super pause before a Heartfire.
// Each test uses a small hand-written fighter whose quarter circle + x does the ability being tested.
public class AbilityTests
{
    private static readonly StageDefinition CloseStart = new() { P1StartX = -20, P2StartX = 20 };

    private static Character MakeFighter(string special)
    {
        var folder = Path.Combine(Path.GetTempPath(), "cherryforge-ability-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "fighter.json"), $$"""
            {
              "name": "Ability Test",
              "sprites": [ { "name": "body", "file": "sprites/body.png", "axis": [20, 90] } ],
              "animations": {
                "stand": { "hurt": [[-15, -80, 15, 0]], "frames": [ { "sprite": "body", "ticks": 10 } ] },
                "punch": {
                  "hurt": [[-15, -80, 15, 0]],
                  "frames": [
                    { "sprite": "body", "ticks": 3 },
                    { "sprite": "body", "ticks": 6, "hit": [[10, -60, 45, -40]] },
                    { "sprite": "body", "ticks": 6 }
                  ]
                },
                "pose": { "hurt": [[-15, -80, 15, 0]], "frames": [ { "sprite": "body", "ticks": 4 }, { "sprite": "body", "ticks": 4 } ] },
                "stance": {
                  "hurt": [[-15, -80, 15, 0]],
                  "frames": [ { "sprite": "body", "ticks": 2 }, { "sprite": "body", "ticks": 40 }, { "sprite": "body", "ticks": 4 } ]
                }
              },
              "moves": {
                "stand-x": {
                  "animation": "punch", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                  "hits": [ { "frame": 2, "damage": 20, "guard": "MA", "pause": [8, 8], "hitTime": 12, "groundVelocity": [-4, 0] } ]
                },
                "strike": {
                  "animation": "punch", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                  "hits": [ { "frame": 2, "damage": 70, "guard": "MA", "pause": [8, 8], "hitTime": 14, "groundVelocity": [-5, 0] } ]
                },
                "special": {{special}}
              },
              "specials": [ { "name": "Special", "move": "special", "inputs": [ { "command": "D, DF, F, x", "time": 15 } ] } ]
            }
            """);
        return Character.Load(Path.Combine(folder, "fighter.json"));
    }

    private const string Pose = "\"animation\": \"pose\", \"stance\": \"stand\", \"physics\": \"stand\", \"velocity\": [0, 0]";

    private static readonly Character Overdrive = MakeFighter($"{{ {Pose}, \"buff\": {{ \"ticks\": 600, \"damage\": 200 }} }}");
    private static readonly Character Flash = MakeFighter($"{{ {Pose}, \"superPause\": 30 }}");
    private static readonly Character Redline = MakeFighter(
        "{ \"animation\": \"stance\", \"stance\": \"stand\", \"physics\": \"stand\", \"velocity\": [0, 0], \"counter\": { \"frames\": [2, 2], \"move\": \"strike\" } }");

    [Fact]
    public void Abilities_load_from_fighter_json()
    {
        var buff = Overdrive.States.Values.Single(s => s.Buff != null).Buff!;
        Assert.Equal(600, buff.Ticks);
        Assert.Equal(200, buff.DamagePercent);
        Assert.Equal(100, buff.SpeedPercent);

        var counter = Redline.States.Values.Single(s => s.Counter != null).Counter!;
        Assert.Equal((2, 2), (counter.FirstFrame, counter.LastFrame));
        Assert.Equal(70, Redline.States[counter.Move].HitDefs[0].Damage);

        Assert.Equal(30, Flash.States.Values.Single(s => s.SuperPause > 0).SuperPause);
    }

    [Fact]
    public void A_damage_buff_doubles_the_next_jab()
    {
        var match = new Match(CloseStart, new Fighter(Overdrive, 1, 1), new Fighter(Overdrive, 2, 2));
        RunUntilFight(match);

        QuarterCircleForward(match);
        Run(match, 20);
        Assert.True(match.P1.IsBuffed);

        match.Tick(new FighterInput(InputButtons.X), FighterInput.None);
        Run(match, 30);

        Assert.Equal(match.P2.MaxLife - 40, match.P2.Life);
    }

    [Fact]
    public void A_counter_stance_turns_the_hit_around()
    {
        var match = new Match(CloseStart, new Fighter(Redline, 1, 1), new Fighter(Redline, 2, 2));
        RunUntilFight(match);

        // P2 faces left, so its quarter circle forward goes towards the left
        match.Tick(FighterInput.None, new FighterInput(InputButtons.Down));
        match.Tick(FighterInput.None, new FighterInput(InputButtons.Down | InputButtons.Left));
        match.Tick(FighterInput.None, new FighterInput(InputButtons.Left));
        match.Tick(FighterInput.None, new FighterInput(InputButtons.Left | InputButtons.X));
        Run(match, 2);

        // P1 jabs straight into the stance
        match.Tick(new FighterInput(InputButtons.X), FighterInput.None);
        Run(match, 40);

        Assert.Equal(match.P2.MaxLife, match.P2.Life);
        Assert.Equal(match.P1.MaxLife - 70, match.P1.Life);
    }

    [Fact]
    public void A_super_pause_freezes_the_fight_and_the_clock()
    {
        var match = new Match(CloseStart, new Fighter(Flash, 1, 1), new Fighter(Flash, 2, 2));
        RunUntilFight(match);
        Run(match, 60);

        // P2 keeps walking back the whole time
        var walkBack = new FighterInput(InputButtons.Right);
        match.Tick(new FighterInput(InputButtons.Down), walkBack);
        match.Tick(new FighterInput(InputButtons.Down | InputButtons.Right), walkBack);
        match.Tick(new FighterInput(InputButtons.Right), walkBack);
        match.Tick(new FighterInput(InputButtons.Right | InputButtons.X), walkBack);

        Assert.Equal(30, match.SuperPauseTime);
        Assert.Same(match.P1, match.SuperPauseOwner);

        var frozenX = match.P2.X;
        int timeLeft = match.TimeLeft;
        for (int i = 0; i < 30; i++)
        {
            match.Tick(FighterInput.None, walkBack);
            Assert.Equal(frozenX, match.P2.X);
        }
        Assert.Equal(timeLeft, match.TimeLeft);
        Assert.Null(match.SuperPauseOwner);

        match.Tick(FighterInput.None, walkBack);
        Assert.NotEqual(frozenX, match.P2.X);
    }

    [Fact]
    public void Rolling_back_mid_buff_replays_the_same_fight()
    {
        var match = new Match(CloseStart, new Fighter(Overdrive, 1, 1), new Fighter(Overdrive, 2, 2));
        RunUntilFight(match);
        QuarterCircleForward(match);
        Run(match, 5);

        var saved = match.Save();
        var checksums = new List<uint>();
        for (int i = 0; i < 120; i++)
        {
            match.Tick(new FighterInput(i % 25 == 0 ? InputButtons.X : InputButtons.Right), FighterInput.None);
            checksums.Add(match.Checksum());
        }

        match.Restore(saved);
        Assert.True(match.P1.IsBuffed);
        for (int i = 0; i < 120; i++)
        {
            match.Tick(new FighterInput(i % 25 == 0 ? InputButtons.X : InputButtons.Right), FighterInput.None);
            Assert.Equal(checksums[i], match.Checksum());
        }
    }

    private static void QuarterCircleForward(Match match)
    {
        match.Tick(new FighterInput(InputButtons.Down), FighterInput.None);
        match.Tick(new FighterInput(InputButtons.Down | InputButtons.Right), FighterInput.None);
        match.Tick(new FighterInput(InputButtons.Right), FighterInput.None);
        match.Tick(new FighterInput(InputButtons.Right | InputButtons.X), FighterInput.None);
    }

    private static void RunUntilFight(Match match)
    {
        for (int i = 0; i < 1000 && match.Phase is not (MatchPhase.FightCall or MatchPhase.Fighting); i++)
            match.Tick(FighterInput.None, FighterInput.None);
        Run(match, 1);
    }

    private static void Run(Match match, int ticks)
    {
        for (int i = 0; i < ticks; i++)
            match.Tick(FighterInput.None, FighterInput.None);
    }
}
