using CherryForge.Core.Characters;
using CherryForge.Core.Cns;
using CherryForge.Core.Fight;
using static CherryForge.Core.Tests.TestFights;

namespace CherryForge.Core.Tests;

// Every fighter has all six buttons (LP MP HP on U I O, LK MK HK on J K L) standing, crouching and in
// the air, and every special is done with arrows only - no diagonals.
public class SixButtonTests
{
    private const InputButtons D = InputButtons.Down, R = InputButtons.Right, X = InputButtons.X, Y = InputButtons.Y;

    public static IEnumerable<object[]> AllFighters => Fighters.Select(id => new object[] { id });

    [Theory]
    [MemberData(nameof(AllFighters))]
    public void Every_fighter_has_all_eighteen_normals(string id)
    {
        var fighter = Load(id);
        foreach (var stance in new[] { "stand", "crouch", "air" })
        {
            foreach (var button in new[] { "x", "y", "z", "a", "b", "c" })
            {
                var name = $"{stance}-{button}";
                var move = fighter.States.Values.SingleOrDefault(s => s.Name == name);
                Assert.True(move != null, $"{id} has no {name}");
                Assert.NotEmpty(move!.HitDefs);

                // and it really can hit: there's a hitbox on the frame its hit starts
                var animation = fighter.FindAnimation(move.Anim ?? move.Number)!;
                foreach (var hit in move.HitDefs)
                    Assert.True(animation.Frames[hit.ActivationElement - 1].AttackBoxes.Count > 0, $"{id} {name} has no hitbox");
            }
        }
    }

    [Theory]
    [MemberData(nameof(AllFighters))]
    public void Heavy_hits_harder_than_light(string id)
    {
        var fighter = Load(id);
        int Damage(string name) => fighter.States.Values.Single(s => s.Name == name).HitDefs.Max(h => h.Damage);

        foreach (var stance in new[] { "stand", "crouch", "air" })
        {
            Assert.True(Damage($"{stance}-z") > Damage($"{stance}-x"), $"{id} {stance}: heavy punch should beat light punch");
            Assert.True(Damage($"{stance}-c") > Damage($"{stance}-a"), $"{id} {stance}: heavy kick should beat light kick");
        }
    }

    [Theory]
    [MemberData(nameof(AllFighters))]
    public void Specials_use_arrows_only(string id)
    {
        foreach (var move in Load(id).SpecialMoves)
        {
            foreach (var command in move.Commands)
            {
                // 1, 3, 7 and 9 are the diagonals on the number pad
                Assert.DoesNotContain(command.Steps, s => s.Direction is 1 or 3 or 7 or 9);
            }
        }
    }

    [Theory]
    [InlineData(InputButtons.X, "stand-x")]
    [InlineData(InputButtons.Y, "stand-y")]
    [InlineData(InputButtons.Z, "stand-z")]
    [InlineData(InputButtons.A, "stand-a")]
    [InlineData(InputButtons.B, "stand-b")]
    [InlineData(InputButtons.C, "stand-c")]
    [InlineData(InputButtons.Down | InputButtons.Z, "crouch-z")]
    [InlineData(InputButtons.Down | InputButtons.C, "crouch-c")]
    public void Each_button_does_its_own_move(InputButtons buttons, string move)
    {
        var temper = Load("temper");
        var match = NewMatch(temper, temper, -100, 100);

        var result = Run(match, 30, p1: Inputs(buttons & InputButtons.Down, buttons));

        Assert.Equal(move, result.P1Moves.FirstOrDefault());
    }

    [Fact]
    public void Temper_s_sweep_is_on_heavy_kick_now()
    {
        var temper = Load("temper");
        Assert.Equal("crouch-c", temper.States[450].Name);
        Assert.Equal(HitHeight.Trip, temper.States[450].HitDefs[0].GroundType);
        Assert.NotEqual(HitHeight.Trip, temper.States[430].HitDefs[0].GroundType);
    }

    [Fact]
    public void Down_then_forward_is_enough_for_a_special()
    {
        // never touches down-forward
        var temper = Load("temper");
        var match = NewMatch(temper, temper, -100, 100);

        var result = Run(match, 30, p1: Inputs(D, D, R, R | X));

        Assert.Equal("breaker", result.P1Moves.FirstOrDefault());
    }

    [Fact]
    public void Rolling_through_the_diagonal_still_works()
    {
        var temper = Load("temper");
        var match = NewMatch(temper, temper, -100, 100);

        var result = Run(match, 30, p1: Inputs(D, D | R, R | X));

        Assert.Equal("breaker", result.P1Moves.FirstOrDefault());
    }

    [Fact]
    public void An_ex_isnt_mistaken_for_the_forge_art_on_the_same_motion()
    {
        // Grind's Knuckle Furnace is down, forward + MP; Body Shop EX is down, forward + LP + MP
        var grind = Load("grind");
        var match = NewMatch(grind, Load("temper"), -100, 100, fullMeters: true);

        var result = Run(match, 30, p1: Inputs(D, R, R | X | Y));

        Assert.Equal("body-shop-ex", result.P1Moves.FirstOrDefault());
    }

    [Fact]
    public void The_move_list_shows_arrows_only()
    {
        foreach (var id in Fighters)
        {
            foreach (var entry in MoveList.For(Load(id)).Where(s => s.Title != "THE BASICS").SelectMany(s => s.Entries))
            {
                Assert.DoesNotContain("↘", entry.Input);
                Assert.DoesNotContain("↙", entry.Input);
            }
        }
    }
}
