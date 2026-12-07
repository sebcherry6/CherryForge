using CherryForge.Core.Cmd;

namespace CherryForge.Core.Fight;

// Remembers a fighter's recent inputs and checks them against CMD commands like "~D, DF, F, x".
//
// Directions are stored as *changes* (down -> down-forward -> forward), not one entry per tick,
// so holding forward isn't the same as tapping it twice. The steps of a command have to show up
// in order within its time limit, with other inputs allowed in between (MUGEN's default).
public sealed class CommandRecognizer
{
    private const int HistoryTicks = 90;

    // a special's button can be pressed a few ticks early or during hit pause and still come out
    private const int ButtonBufferTicks = 3;

    // a normal pressed this many ticks before you can act again still comes out the moment you can
    public const int NormalBufferTicks = 4;

    private static readonly InputButtons[] AllButtons =
    {
        InputButtons.A, InputButtons.B, InputButtons.C,
        InputButtons.X, InputButtons.Y, InputButtons.Z, InputButtons.Start, InputButtons.Forge
    };

    private readonly List<(int Direction, long Tick)> _directions = new();
    private readonly List<(InputButtons Button, long Tick)> _presses = new();
    private int _lastDirection = 5;
    private InputButtons _lastHeld;
    private long _tick;

    // presses up to this tick have already started something, so they can't come out again from the buffer
    private long _consumedTick = -1;

    // buttons that went down this tick
    public InputButtons Pressed { get; private set; }

    // frozen = the fighter is in hit pause. Those ticks don't count against the time limits,
    // so a special input during the freeze still comes out when it ends (it can cancel the move that hit).
    public void Record(FighterInput input, int facing, bool frozen = false)
    {
        if (!frozen)
            _tick++;

        int direction = input.RelativeDirection(facing);
        if (direction != _lastDirection)
        {
            _directions.Add((direction, _tick));
            _lastDirection = direction;
        }

        Pressed = input.Held & ~_lastHeld & InputButtons.Attacks;
        _lastHeld = input.Held;
        foreach (var button in AllButtons)
        {
            if ((Pressed & button) != 0)
                _presses.Add((button, _tick));
        }

        _directions.RemoveAll(d => d.Tick < _tick - HistoryTicks);
        _presses.RemoveAll(p => p.Tick < _tick - HistoryTicks);
    }

    // Two buttons pressed together - one of them this tick, the other within the last few ticks.
    // Throws and throw escapes use light punch + light kick, and nobody hits both on exactly the same tick.
    public bool PressedTogether(InputButtons first, InputButtons second, int within = 3)
    {
        if ((Pressed & (first | second)) == 0)
            return false;

        bool Recent(InputButtons button) => _presses.Any(p => p.Button == button && p.Tick >= _tick - within);
        return Recent(first) && Recent(second);
    }

    // Buttons pressed in the last few ticks that haven't started anything yet - so a button pressed
    // just before a move or a hit reaction ends still comes out the moment the fighter is free.
    public InputButtons Buffered(int ticks)
    {
        var buttons = InputButtons.None;
        foreach (var (button, tick) in _presses)
        {
            if (tick > _consumedTick && tick > _tick - ticks)
                buttons |= button;
        }
        return buttons;
    }

    // something just started: every press so far has been used
    public void Consume() => _consumedTick = _tick;

    // forget everything, e.g. at the start of a round
    public void Clear()
    {
        _directions.Clear();
        _presses.Clear();
        Pressed = InputButtons.None;
        _consumedTick = _tick;
    }

    public CommandSnapshot Save() => new(
        _directions.ToArray(), _presses.ToArray(), _lastDirection, _lastHeld, _tick, Pressed, _consumedTick);

    public void Restore(CommandSnapshot snapshot)
    {
        _directions.Clear();
        _directions.AddRange(snapshot.Directions);
        _presses.Clear();
        _presses.AddRange(snapshot.Presses);
        _lastDirection = snapshot.LastDirection;
        _lastHeld = snapshot.LastHeld;
        _tick = snapshot.Tick;
        Pressed = snapshot.Pressed;
        _consumedTick = snapshot.ConsumedTick;
    }

    public bool Matches(CommandDefinition command)
    {
        if (!command.IsSupported || command.Steps.Count == 0)
            return false;

        long earliest = _tick - command.TimeLimit;
        int step = command.Steps.Count - 1;
        int searchFrom = _directions.Count - 1;
        var last = command.Steps[step];

        if (last.Direction == 0)
        {
            // the button(s) at the end must have been pressed in the last few ticks
            if (!AllPressedSince(last.Buttons, _tick - ButtonBufferTicks))
                return false;
            step--;
        }
        else
        {
            // a command that ends on a direction (like F, F for a dash) fires the moment it's tapped
            if (searchFrom < 0 || _directions[searchFrom].Tick != _tick || _directions[searchFrom].Direction != last.Direction)
                return false;
            step--;
            searchFrom--;
        }

        for (; step >= 0; step--)
        {
            int wanted = command.Steps[step].Direction;
            while (searchFrom >= 0 && _directions[searchFrom].Direction != wanted)
                searchFrom--;

            if (searchFrom < 0 || _directions[searchFrom].Tick < earliest)
                return false;
            searchFrom--;
        }

        return true;
    }

    private bool AllPressedSince(InputButtons buttons, long since)
    {
        foreach (var button in AllButtons)
        {
            if ((buttons & button) != 0 && !_presses.Any(p => p.Button == button && p.Tick >= since))
                return false;
        }
        return true;
    }
}
