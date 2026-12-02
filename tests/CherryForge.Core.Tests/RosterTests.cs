using CherryForge.Core.Characters;

namespace CherryForge.Core.Tests;

// Fighter profiles and the character select grid's order.
public class RosterTests
{
    private static readonly Character Temper = Character.Load(TestContent.PathTo("fighters", "temper", "fighter.json"));
    private static readonly Character Kfm = Character.Load(TestContent.PathTo("chars", "kfm", "kfm.def"));
    private static readonly string RosterFile = TestContent.PathTo("roster.json");

    [Fact]
    public void Temper_has_his_profile()
    {
        Assert.Equal("temper", Temper.Id);
        Assert.Equal("TEMPER", Temper.Profile.ForgeName);
        Assert.Equal("Kade Vorhal", Temper.Profile.RealName);
        Assert.False(string.IsNullOrWhiteSpace(Temper.Profile.Bio));
    }

    [Fact]
    public void A_fighter_without_a_profile_just_shows_its_name()
    {
        Assert.Equal("kfm", Kfm.Id);
        Assert.Equal("KUNG FU MAN", Kfm.Profile.ForgeName);
        Assert.Equal("", Kfm.Profile.Bio);
    }

    [Fact]
    public void The_launch_roster_comes_first_with_unmade_fighters_locked()
    {
        var roster = Roster.Arrange(RosterFile, new[] { Kfm, Temper });

        // ten launch slots, then the test character on the end
        Assert.Equal(11, roster.Count);
        Assert.Same(Temper, roster[0].Character);
        Assert.Equal("ARC", roster[1].Name);
        Assert.True(roster[1].IsLocked);
        Assert.Equal(9, roster.Take(10).Count(e => e.IsLocked));
        Assert.Same(Kfm, roster[10].Character);
    }

    [Fact]
    public void Without_a_roster_file_everyone_is_listed_in_order()
    {
        var roster = Roster.Arrange(null, new[] { Temper, Kfm });

        Assert.Equal(new[] { "TEMPER", "KUNG FU MAN" }, roster.Select(e => e.Name));
        Assert.DoesNotContain(roster, e => e.IsLocked);
    }
}
