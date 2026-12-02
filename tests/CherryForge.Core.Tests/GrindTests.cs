using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Numerics;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Tests;

// Grind's greybox: loads, has everything the engine needs, and actually fights.
public class GrindTests
{
    private static readonly Character Grind = Character.Load(TestContent.PathTo("fighters", "grind", "fighter.json"));
    private static readonly Character Temper = Character.Load(TestContent.PathTo("fighters", "temper", "fighter.json"));

    [Fact]
    public void He_is_on_the_roster_and_playable()
    {
        Assert.Equal("grind", Grind.Id);
        Assert.Equal("GRIND", Grind.Profile.ForgeName);
        Assert.Equal("Dez Malloy", Grind.Profile.RealName);
        Assert.False(Grind.Profile.Npc);

        var roster = Roster.Arrange(TestContent.PathTo("roster.json"), new[] { Temper, Grind });
        var slot = Assert.Single(roster, e => e.Name == "GRIND");
        Assert.False(slot.IsLocked);
        Assert.Same(Grind, slot.Character);
    }

    [Fact]
    public void He_is_drawn_at_hd_size_with_every_standard_animation()
    {
        Assert.Equal(Fix.One / 4, new Fighter(Grind, 1, 1).Scale);
        foreach (var (name, number) in StandardNames.Animations)
            Assert.True(Grind.FindAnimation(number) != null, $"Grind has no \"{name}\" animation");
    }

    [Fact]
    public void Every_hit_lands_on_a_frame_with_a_hitbox()
    {
        foreach (var state in Grind.States.Values)
        {
            var animation = Grind.FindAnimation(state.Anim ?? state.Number);
            Assert.NotNull(animation);
            foreach (var hit in state.HitDefs)
            {
                var frame = animation!.Frames[hit.ActivationElement - 1];
                Assert.True(frame.AttackBoxes.Count > 0, $"{state.Name}: hit on frame {hit.ActivationElement} has no hitbox");
            }
        }
    }

    [Fact]
    public void His_moves_cost_what_they_should()
    {
        int PowerFor(string name) => Assert.Single(Grind.SpecialMoves, m => m.CommandName == name).RequiredPower;

        Assert.Equal(3000, PowerFor("Last Round"));
        Assert.Equal(1000, PowerFor("Knuckle Furnace"));
        Assert.Equal(0, PowerFor("Body Shop"));
        Assert.Equal(0, PowerFor("Haymaker"));
        Assert.True(Assert.Single(Grind.SpecialMoves, m => m.CommandName == "Lights Out").IsMeltdown);
    }

    [Fact]
    public void Body_shop_is_three_hooks_and_ring_rust_is_a_damage_buff()
    {
        var bodyShop = Grind.States.Values.Single(s => s.Name == "body-shop");
        Assert.Equal(3, bodyShop.HitDefs.Count);

        var ringRust = Grind.States.Values.Single(s => s.Name == "ring-rust");
        Assert.NotNull(ringRust.Buff);
        Assert.True(ringRust.Buff!.DamagePercent > 100);

        var lightsOut = Grind.States.Values.Single(s => s.Name == "lights-out");
        Assert.Equal("burn", lightsOut.Finish!.Effect);
    }

    [Fact]
    public void He_and_Temper_fight_the_same_way_every_time()
    {
        Match NewMatch() => new(new StageDefinition(), new Fighter(Grind, 1, 1), new Fighter(Temper, 2, 1));
        var first = NewMatch();
        var second = NewMatch();
        var cpu1 = new CpuController(7) { BlockChance = 0.3f };
        var cpu2 = new CpuController(8) { BlockChance = 0.3f };

        for (int tick = 0; tick < 2000; tick++)
        {
            var p1 = cpu1.NextInput(first.P1, first.P2);
            var p2 = cpu2.NextInput(first.P2, first.P1);
            first.Tick(p1, p2);
            second.Tick(p1, p2);
            Assert.True(first.Checksum() == second.Checksum(), $"the fights went different ways on tick {tick}");
        }

        Assert.True(first.P1.Life < first.P1.MaxLife || first.P2.Life < first.P2.MaxLife || first.RoundNumber > 1);
    }
}
