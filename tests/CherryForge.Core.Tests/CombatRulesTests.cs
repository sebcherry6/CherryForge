using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Tests;

// The rules every fight runs on: Overheat (the comeback rule) and wall bounces.
public class CombatRulesTests
{
    private static readonly Character Temper = Character.Load(TestContent.PathTo("fighters", "temper", "fighter.json"));
    private static readonly Character Grind = Character.Load(TestContent.PathTo("fighters", "grind", "fighter.json"));

    private static readonly MatchRules NoIntros = new() { PlayIntros = false };

    private static void TickUntilFighting(Match match)
    {
        for (int i = 0; i < 600 && match.Phase != MatchPhase.Fighting; i++)
            match.Tick(FighterInput.None, FighterInput.None);
        Assert.Equal(MatchPhase.Fighting, match.Phase);
    }

    // presses a button for one tick on one side, waits, and returns every event that happened
    private static List<MatchEventKind> Press(Match match, InputButtons p1, InputButtons p2, int wait = 60)
    {
        var events = new List<MatchEventKind>();
        for (int i = 0; i < wait; i++)
        {
            match.Tick(new FighterInput(i == 0 ? p1 : InputButtons.None), new FighterInput(i == 0 ? p2 : InputButtons.None));
            events.AddRange(match.Events.Select(e => e.Kind));
        }
        return events;
    }

    [Fact]
    public void Dropping_below_30_percent_overheats_you_once()
    {
        // P1 starts at 32%, one jab from P2 takes them under
        var rules = new MatchRules { PlayIntros = false, P1StartLife = 320 };
        var match = new Match(new StageDefinition { P1StartX = -20, P2StartX = 20 }, new Fighter(Temper, 1, 1), new Fighter(Temper, 2, 2), rules);
        TickUntilFighting(match);
        Assert.False(match.P1.Overheated);

        var events = Press(match, InputButtons.None, InputButtons.X);
        Assert.True(match.P1.Life < 300);
        Assert.True(match.P1.Overheated);
        Assert.Single(events, e => e == MatchEventKind.Overheat);

        // getting hit again doesn't set it off again
        events = Press(match, InputButtons.None, InputButtons.X);
        Assert.DoesNotContain(MatchEventKind.Overheat, events);
    }

    [Fact]
    public void Overheated_fighters_hit_harder()
    {
        int JabDamage(int? p1Life)
        {
            var rules = new MatchRules { PlayIntros = false, P1StartLife = p1Life };
            var match = new Match(new StageDefinition { P1StartX = -20, P2StartX = 20 }, new Fighter(Temper, 1, 1), new Fighter(Temper, 2, 2), rules);
            TickUntilFighting(match);
            Assert.Equal(p1Life is < 300, match.P1.Overheated);

            int before = match.P2.Life;
            Press(match, InputButtons.X, InputButtons.None);
            return before - match.P2.Life;
        }

        int normal = JabDamage(null);
        int overheated = JabDamage(200);
        Assert.True(normal > 0, "the jab never landed");
        Assert.True(overheated > normal, $"overheated jab did {overheated}, normal {normal}");
    }

    [Fact]
    public void Overheat_cools_off_for_the_next_round()
    {
        var rules = new MatchRules { PlayIntros = false, P1StartLife = 200, RoundsToWin = 2 };
        var match = new Match(new StageDefinition(), new Fighter(Temper, 1, 1), new Fighter(Temper, 2, 2), rules);
        var cpu1 = new CpuController(51);
        var cpu2 = new CpuController(52);

        for (int i = 0; i < 60 * 150 && match.RoundNumber == 1; i++)
            match.Tick(cpu1.NextInput(match.P1, match.P2), cpu2.NextInput(match.P2, match.P1));

        Assert.Equal(2, match.RoundNumber);
        Assert.False(match.P1.Overheated);
        Assert.False(match.P2.Overheated);
    }

    [Fact]
    public void Haymaker_bounces_them_off_the_edge_of_the_screen()
    {
        // a fixed camera with Temper near the right-hand edge
        var stage = new StageDefinition { CameraBoundLeft = 0, CameraBoundRight = 0, P1StartX = 70, P2StartX = 110 };
        var match = new Match(stage, new Fighter(Grind, 1, 1), new Fighter(Temper, 2, 1), NoIntros);
        TickUntilFighting(match);

        // down, down-back, back + middle punch (facing right)
        var motion = new[] { InputButtons.Down, InputButtons.Down, InputButtons.Down | InputButtons.Left, InputButtons.Down | InputButtons.Left,
                             InputButtons.Left, InputButtons.Left, InputButtons.Left | InputButtons.Y };
        var events = new List<MatchEventKind>();
        float furthest = 0;
        bool cameBack = false;
        for (int i = 0; i < 150; i++)
        {
            match.Tick(new FighterInput(i < motion.Length ? motion[i] : InputButtons.None), FighterInput.None);
            events.AddRange(match.Events.Select(e => e.Kind));
            float x = match.P2.X.ToFloat();
            if (events.Contains(MatchEventKind.WallBounce) && x < furthest - 5)
                cameBack = true;
            furthest = Math.Max(furthest, x);
        }

        Assert.Contains(MatchEventKind.HeavyHit, events);
        Assert.Single(events, e => e == MatchEventKind.WallBounce);
        Assert.True(cameBack, "they didn't come back off the wall");
    }

    [Fact]
    public void A_normal_knockdown_doesnt_bounce()
    {
        var stage = new StageDefinition { CameraBoundLeft = 0, CameraBoundRight = 0, P1StartX = 70, P2StartX = 110 };
        var match = new Match(stage, new Fighter(Grind, 1, 1), new Fighter(Temper, 2, 1), NoIntros);
        TickUntilFighting(match);

        // the uppercut knocks down but has no wall bounce
        var events = Press(match, InputButtons.Down | InputButtons.Y, InputButtons.None, wait: 120);
        Assert.DoesNotContain(MatchEventKind.WallBounce, events);
    }

    [Fact]
    public void Rollback_keeps_overheat_and_wall_bounces()
    {
        var rules = new MatchRules { PlayIntros = false, P1StartLife = 200 };
        var match = new Match(new StageDefinition(), new Fighter(Grind, 1, 1), new Fighter(Temper, 2, 1), rules);
        var cpu1 = new CpuController(61);
        var cpu2 = new CpuController(62);

        var inputs = new List<(FighterInput, FighterInput)>();
        for (int i = 0; i < 1500; i++)
        {
            var step = (cpu1.NextInput(match.P1, match.P2), cpu2.NextInput(match.P2, match.P1));
            inputs.Add(step);
            match.Tick(step.Item1, step.Item2);
        }

        var saved = match.Save();
        uint checksum = match.Checksum();
        foreach (var (p1, p2) in inputs.Take(300))
            match.Tick(p1, p2);
        match.Restore(saved);
        Assert.Equal(checksum, match.Checksum());
    }
}
