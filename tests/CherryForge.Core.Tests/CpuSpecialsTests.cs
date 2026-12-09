using CherryForge.Core.Fight;
using static CherryForge.Core.Tests.TestFights;

namespace CherryForge.Core.Tests;

// The CPU fights with each fighter's own specials, typing their real inputs like a player would.
public class CpuSpecialsTests
{
    public static IEnumerable<object[]> LaunchFighters =>
        Fighters.Where(id => id is not ("cindrex-enforcer" or "crucible")).Select(id => new object[] { id });

    // the move names CPUs playing this fighter started against a Temper who just stands there - three
    // fights with different seeds, so the test is about what the CPU does, not one lucky roll
    private static List<string> MovesUsed(string id, CpuLevel level, float p1X = -60, float p2X = 60, int seconds = 60)
    {
        var moves = new List<string>();
        foreach (int seed in new[] { 7, 8, 9 })
        {
            var match = NewMatch(Load(id), Load("temper"), p1X, p2X);
            var cpu = CpuController.For(level, seed);
            moves.AddRange(Run(match, seconds * 60, p1: _ => cpu.NextInput(match.P1, match.P2).Held).P1Moves);
        }
        return moves;
    }

    // the moves behind a fighter's free specials (not the dash, meter moves, EX or the Meltdown)
    private static HashSet<string> OwnSpecials(string id)
    {
        var fighter = Load(id);
        return fighter.SpecialMoves
            .Where(m => m.RequiredPower == 0 && !m.IsMeltdown && !m.IsEnhanced && !m.InAir && m.StateNumber is not (100 or 105))
            .Select(m => fighter.States[m.StateNumber].Name)
            .ToHashSet();
    }

    [Theory]
    [MemberData(nameof(LaunchFighters))]
    public void The_cpu_uses_the_fighters_own_specials(string id)
    {
        var own = OwnSpecials(id);
        var used = MovesUsed(id, CpuLevel.Normal).Where(own.Contains).Distinct().ToList();

        Assert.True(used.Count >= 2, $"{id}'s CPU only used [{string.Join(", ", used)}] of [{string.Join(", ", own)}]");
    }

    [Theory]
    [InlineData("kiln")]
    [InlineData("hamon")]
    [InlineData("flux")]
    public void At_range_it_throws_its_projectile(string id)
    {
        var fighter = Load(id);
        var projectile = fighter.SpecialMoves
            .Where(m => m.RequiredPower == 0 && m.RequiredKi == 0 && !m.IsEnhanced)
            .Select(m => fighter.States[m.StateNumber])
            .First(s => s.Projectile != null).Name;

        Assert.Contains(projectile, MovesUsed(id, CpuLevel.Normal, -140, 140, seconds: 30));
    }

    [Fact]
    public void A_down_down_special_comes_out()
    {
        // Solder's mine is down, down + LP - the CPU has to let go between the two downs
        Assert.Contains("spark-mine", MovesUsed("solder", CpuLevel.Normal, seconds: 90));
    }

    [Fact]
    public void It_uses_the_buffs_and_counters_too()
    {
        // Temper's Redline (a counter) and Overdrive (a buff) don't hit anything, but the CPU still uses them
        var used = MovesUsed("temper", CpuLevel.Normal);
        Assert.True(used.Contains("redline") || used.Contains("overdrive"), "Temper never used Redline or Overdrive");
    }

    [Fact]
    public void Grapplers_walk_in_and_grab()
    {
        var used = MovesUsed("anvil", CpuLevel.Normal);
        Assert.True(used.Contains("forge-press") || used.Contains("hammerlock"), "Anvil never went for a grab");
    }

    [Fact]
    public void Hard_grapplers_go_for_their_grabs_up_close()
    {
        var used = MovesUsed("anvil", CpuLevel.Hard, -30, 30);
        Assert.True(used.Contains("forge-press") || used.Contains("hammerlock"), "Anvil never went for a grab");
    }

    [Fact]
    public void With_a_bar_it_sometimes_does_the_ex_version()
    {
        var match = NewMatch(Load("arc"), Load("temper"), -60, 60, fullMeters: true);
        var cpu = CpuController.For(CpuLevel.Hard, 7);

        var used = Run(match, 90 * 60, p1: _ => cpu.NextInput(match.P1, match.P2).Held).P1Moves;

        Assert.Contains("live-wire-ex", used);
    }
}
