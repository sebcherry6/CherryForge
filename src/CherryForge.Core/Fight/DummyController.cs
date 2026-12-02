
namespace CherryForge.Core.Fight;

// What the training dummy in the Combat Lab does.
public enum DummyMode
{
    Stand,
    Crouch,
    Jump,
    Block,    // blocks everything, high or low as needed
    Fight     // fights back like a CPU opponent
}

// Drives the Combat Lab dummy. Block mode reads the attack that's coming and guards it the right way.
public sealed class DummyController
{
    private readonly CpuController _cpu = new(seed: 5) { BlockChance = 0.5f };

    public DummyMode Mode { get; set; } = DummyMode.Stand;

    public FighterInput NextInput(Fighter self, Fighter opponent)
    {
        var back = opponent.X >= self.X ? InputButtons.Left : InputButtons.Right;

        return Mode switch
        {
            DummyMode.Crouch => new FighterInput(InputButtons.Down),
            DummyMode.Jump => new FighterInput(InputButtons.Up),
            DummyMode.Block => opponent.IsThreatening
                ? new FighterInput(back | (MustBlockLow(opponent) ? InputButtons.Down : InputButtons.None))
                : FighterInput.None,
            DummyMode.Fight => _cpu.NextInput(self, opponent),
            _ => FighterInput.None
        };
    }

    // a low or a sweep can't be blocked standing
    private static bool MustBlockLow(Fighter attacker)
    {
        var hit = attacker.ActiveHitDef ?? attacker.ActiveState?.HitDefs.FirstOrDefault();
        return hit != null && !hit.CanBeGuarded('H') && hit.CanBeGuarded('L');
    }
}
