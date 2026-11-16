using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Numerics;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Tests;

// Runs real fights between two Kung Fu Men, tick by tick, without any graphics.
public class MatchTests
{
    private static readonly Character Kfm = Character.Load(TestContent.PathTo("chars", "kfm", "kfm.def"));

    // start them 40 pixels apart so a standing jab can reach
    private static readonly StageDefinition CloseStart = new() { P1StartX = -20, P2StartX = 20 };

    [Fact]
    public void Round_one_goes_through_the_intro_and_round_call_before_the_fight()
    {
        var match = NewMatch();
        Assert.Equal(MatchPhase.Intro, match.Phase);

        RunUntilFight(match);

        // control switches on at the start of the next tick
        Run(match, 1);
        Assert.True(match.P1.ControlEnabled);
        Assert.Equal(1, match.RoundNumber);
    }

    [Fact]
    public void Standing_jab_hits_for_23()
    {
        var match = NewMatch();
        RunUntilFight(match);

        Press(match, p1: InputButtons.X);
        Run(match, 30);

        Assert.Equal(1000 - 23, match.P2.Life);
    }

    [Fact]
    public void Holding_back_blocks_the_jab()
    {
        var match = NewMatch();
        RunUntilFight(match);

        // P2 is on the right, so back is Right
        for (int i = 0; i < 30; i++)
            match.Tick(new FighterInput(i == 0 ? InputButtons.X : InputButtons.None), new FighterInput(InputButtons.Right));

        Assert.Equal(1000, match.P2.Life);
    }

    [Fact]
    public void Kung_fu_palm_comes_out_from_a_quarter_circle()
    {
        var match = NewMatch();
        RunUntilFight(match);

        // facing right: down, down-forward, forward + x
        match.Tick(new FighterInput(InputButtons.Down), FighterInput.None);
        match.Tick(new FighterInput(InputButtons.Down | InputButtons.Right), FighterInput.None);
        match.Tick(new FighterInput(InputButtons.Right), FighterInput.None);
        match.Tick(new FighterInput(InputButtons.Right | InputButtons.X), FighterInput.None);

        Assert.Equal(FighterState.Attack, match.P1.State);
        Assert.Equal(1000, match.P1.ActiveState?.Number);

        Run(match, 60);
        Assert.True(match.P2.Life < 1000);
    }

    [Fact]
    public void Fighters_cannot_walk_through_each_other()
    {
        var match = NewMatch();
        RunUntilFight(match);

        for (int i = 0; i < 60; i++)
            match.Tick(new FighterInput(InputButtons.Right), FighterInput.None);

        Assert.True(match.P1.X < match.P2.X);
    }

    [Fact]
    public void A_jump_goes_up_and_comes_back_down()
    {
        var match = NewMatch();
        RunUntilFight(match);

        float highest = 0;
        for (int i = 0; i < 80; i++)
        {
            match.Tick(new FighterInput(i < 5 ? InputButtons.Up : InputButtons.None), FighterInput.None);
            highest = Math.Min(highest, match.P1.Y.ToFloat());
        }

        Assert.True(highest < -60, $"only got to {highest}");
        Assert.Equal(Fix.Zero, match.P1.Y);
    }

    [Fact]
    public void Draining_a_fighters_life_ends_the_round()
    {
        var match = NewMatch();
        RunUntilFight(match);

        // keep jabbing until someone goes down
        for (int i = 0; i < 4000 && match.Phase != MatchPhase.RoundOver; i++)
            match.Tick(new FighterInput(i % 20 == 0 ? InputButtons.X : InputButtons.Right), FighterInput.None);

        Assert.Equal(MatchPhase.RoundOver, match.Phase);
        Assert.Equal(match.P1, match.RoundWinner);
        Assert.Equal(1, match.P1Wins);
    }

    [Fact]
    public void Two_cpu_players_can_play_a_whole_match()
    {
        var match = NewMatch(new StageDefinition());
        var cpu1 = new CpuController(1) { BlockChance = 0.2f };
        var cpu2 = new CpuController(2) { BlockChance = 0.2f };

        // 99 second rounds, up to five of them - plenty of ticks
        for (int i = 0; i < 60 * 60 * 10 && match.Phase != MatchPhase.MatchOver; i++)
            match.Tick(cpu1.NextInput(match.P1, match.P2), cpu2.NextInput(match.P2, match.P1));

        Assert.Equal(MatchPhase.MatchOver, match.Phase);
        Assert.True(match.P1Wins >= Match.RoundsToWin || match.P2Wins >= Match.RoundsToWin);
    }

    private static Match NewMatch(StageDefinition? stage = null) =>
        new(stage ?? CloseStart, new Fighter(Kfm, 1, 1), new Fighter(Kfm, 2, 2));

    private static void RunUntilFight(Match match)
    {
        for (int i = 0; i < 1000 && match.Phase is not (MatchPhase.FightCall or MatchPhase.Fighting); i++)
            match.Tick(FighterInput.None, FighterInput.None);

        Assert.True(match.Phase is MatchPhase.FightCall or MatchPhase.Fighting);
    }

    private static void Press(Match match, InputButtons p1 = InputButtons.None, InputButtons p2 = InputButtons.None) =>
        match.Tick(new FighterInput(p1), new FighterInput(p2));

    private static void Run(Match match, int ticks)
    {
        for (int i = 0; i < ticks; i++)
            match.Tick(FighterInput.None, FighterInput.None);
    }
}
