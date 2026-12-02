using CherryForge.Core.Characters;

namespace CherryForge.Core.Tests;

// Fighter profiles and the character select grid's order.
public class RosterTests
{
    private static readonly Character Temper = Character.Load(TestContent.PathTo("fighters", "temper", "fighter.json"));
    private static readonly Character Extra = TestContent.HandWrittenFighter();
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
        Assert.Equal("test-fighter", Extra.Id);
        Assert.Equal("TEST FIGHTER", Extra.Profile.ForgeName);
        Assert.Equal("", Extra.Profile.Bio);
    }

    [Fact]
    public void The_launch_roster_comes_first_with_unmade_fighters_locked()
    {
        var roster = Roster.Arrange(RosterFile, new[] { Extra, Temper });

        // ten launch slots, then the fighter that isn't on the roster on the end
        Assert.Equal(11, roster.Count);
        Assert.Same(Temper, roster[0].Character);
        Assert.Equal("ARC", roster[1].Name);
        Assert.True(roster[1].IsLocked);
        Assert.Equal(9, roster.Take(10).Count(e => e.IsLocked));
        Assert.Same(Extra, roster[10].Character);
    }

    [Fact]
    public void Without_a_roster_file_everyone_is_listed_in_order()
    {
        var roster = Roster.Arrange(null, new[] { Temper, Extra });

        Assert.Equal(new[] { "TEMPER", "TEST FIGHTER" }, roster.Select(e => e.Name));
        Assert.DoesNotContain(roster, e => e.IsLocked);
    }
}
