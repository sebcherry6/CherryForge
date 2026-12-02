using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Tests;

// Meltdowns: after the winning KO the loser gets up dazed, "STRIKE WHILE IT'S HOT" gives the winner
// three seconds, and their Meltdown command finishes the match.
public class MeltdownTests
{
    private static readonly StageDefinition CloseStart = new() { P1StartX = -20, P2StartX = 20 };

    // one jab is a KO, so a match is two jabs; forward, down, forward + x is the Meltdown
    private static readonly Character Finisher = MakeFighter();

    private static Character MakeFighter()
    {
        var folder = Path.Combine(Path.GetTempPath(), "cherryforge-meltdown-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "fighter.json"), """
            {
              "name": "Meltdown Test",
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
                "finisher": { "frames": [ { "sprite": "body", "ticks": 6 }, { "sprite": "body", "ticks": 30 }, { "sprite": "body", "ticks": 10 } ] }
              },
              "moves": {
                "stand-x": {
                  "animation": "punch", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                  "hits": [ { "frame": 2, "damage": 1000, "guard": "MA", "pause": [8, 8], "hitTime": 12, "groundVelocity": [-4, 0] } ]
                },
                "finisher": {
                  "animation": "finisher", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                  "finish": { "frame": 2, "effect": "burn", "range": 60 }
                }
              },
              "specials": [
                { "name": "Finisher", "move": "finisher", "meltdown": true, "inputs": [ { "command": "F, D, F, x", "time": 20 } ] }
              ]
            }
            """);
        return Character.Load(Path.Combine(folder, "fighter.json"));
    }

    private static Match NewMatch() => new(CloseStart, new Fighter(Finisher, 1, 1), new Fighter(Finisher, 2, 2));

    // P1 jabs until the match is won and the Meltdown window opens
    private static void PlayToMeltdown(Match match)
    {
        for (int i = 0; i < 5000 && match.Phase != MatchPhase.Meltdown; i++)
            match.Tick(new FighterInput(i % 20 == 0 ? InputButtons.X : InputButtons.None), FighterInput.None);
        Assert.Equal(MatchPhase.Meltdown, match.Phase);
    }

    private static void EnterMeltdown(Match match)
    {
        var forward = match.P2.X > match.P1.X ? InputButtons.Right : InputButtons.Left;
        match.Tick(new FighterInput(forward), FighterInput.None);
        match.Tick(new FighterInput(InputButtons.Down), FighterInput.None);
        match.Tick(new FighterInput(forward), FighterInput.None);
        match.Tick(new FighterInput(forward | InputButtons.X), FighterInput.None);
    }

    private static void RunUntilOver(Match match)
    {
        for (int i = 0; i < 2000 && match.Phase != MatchPhase.MatchOver; i++)
            match.Tick(FighterInput.None, FighterInput.None);
    }

    [Fact]
    public void The_winning_ko_opens_the_meltdown_window()
    {
        var match = NewMatch();
        PlayToMeltdown(match);

        Assert.True(match.StrikeWhileHot);
        Assert.Same(match.P2, match.MeltdownVictim);
        Assert.Equal(FighterState.Dazed, match.P2.State);
        Assert.Equal(2, match.P1Wins);
    }

    [Fact]
    public void Entering_the_meltdown_finishes_the_match()
    {
        var match = NewMatch();
        PlayToMeltdown(match);

        EnterMeltdown(match);
        Assert.Equal(FighterState.Attack, match.P1.State);
        Assert.NotNull(match.P1.ActiveState?.Finish);
        Assert.False(match.StrikeWhileHot);

        RunUntilOver(match);
        Assert.Equal("burn", match.FinishEffect);
        Assert.Same(match.P1, match.MatchWinner);
    }

    [Fact]
    public void Missing_the_window_still_ends_the_match()
    {
        var match = NewMatch();
        PlayToMeltdown(match);

        RunUntilOver(match);

        Assert.Equal(MatchPhase.MatchOver, match.Phase);
        Assert.Null(match.FinishEffect);
        Assert.Same(match.P1, match.MatchWinner);
        Assert.NotEqual(FighterState.Dazed, match.P2.State);
    }

    [Fact]
    public void A_meltdown_command_does_nothing_mid_fight()
    {
        var match = NewMatch();
        for (int i = 0; i < 1000 && match.Phase is not (MatchPhase.FightCall or MatchPhase.Fighting); i++)
            match.Tick(FighterInput.None, FighterInput.None);
        match.Tick(FighterInput.None, FighterInput.None);

        EnterMeltdown(match);

        // the x at the end is just a jab
        Assert.Equal(200, match.P1.ActiveState?.Number);
    }

    [Fact]
    public void Rolling_back_through_a_meltdown_replays_it_exactly()
    {
        var match = NewMatch();
        PlayToMeltdown(match);
        var saved = match.Save();

        var checksums = new List<uint>();
        EnterMeltdown(match);
        for (int i = 0; i < 200; i++)
        {
            match.Tick(FighterInput.None, FighterInput.None);
            checksums.Add(match.Checksum());
        }

        match.Restore(saved);
        EnterMeltdown(match);
        for (int i = 0; i < 200; i++)
        {
            match.Tick(FighterInput.None, FighterInput.None);
            Assert.Equal(checksums[i], match.Checksum());
        }
    }

    [Fact]
    public void The_cpu_goes_for_its_meltdown()
    {
        var match = NewMatch();
        PlayToMeltdown(match);
        var cpu = new CpuController(9);

        for (int i = 0; i < Match.MeltdownWindow && match.FinishEffect == null; i++)
            match.Tick(cpu.NextInput(match.P1, match.P2), FighterInput.None);
        RunUntilOver(match);

        Assert.Equal("burn", match.FinishEffect);
    }
}
