using CherryForge.Core.Numerics;

namespace CherryForge.Core.Fight;

// A simple computer opponent so one person can test fights.
// It presses the same buttons a player would (including motion inputs for specials),
// so it exercises the input and command code too.
public sealed class CpuController
{
    private readonly Random _random;
    private readonly Queue<InputButtons> _queue = new();
    private bool _blockingThisAttack;
    private bool _projectileSeen;
    private bool _blockingProjectile;
    private int _lastOpponentStateTime = int.MaxValue;

    // when caught in a throw: the tick it'll try to escape on (0 = it's not going to)
    private bool _caught;
    private int _caughtTicks;
    private int _escapeOnTick;

    // 0 = never blocks, 1 = blocks everything it can
    public float BlockChance { get; set; } = 0.45f;

    public CpuController(int seed) => _random = new Random(seed);

    public FighterInput NextInput(Fighter self, Fighter opponent)
    {
        if (self.State == FighterState.Thrown)
            return TryEscape();
        _caught = false;

        if (!self.ControlEnabled)
        {
            _queue.Clear();
            return FighterInput.None;
        }

        var forward = opponent.X >= self.X ? InputButtons.Right : InputButtons.Left;
        var back = forward == InputButtons.Right ? InputButtons.Left : InputButtons.Right;
        int distance = Fix.Abs(opponent.X - self.X).ToInt();

        // the Meltdown window: usually go for it, after a short "deciding" pause
        if (self.MeltdownAllowed)
        {
            if (_queue.Count == 0 && _random.NextDouble() < 0.04)
                QueueMeltdown(self, forward, back);
            return _queue.Count > 0 ? new FighterInput(_queue.Dequeue()) : FighterInput.None;
        }

        if (ShouldBlock(self, opponent, distance))
        {
            _queue.Clear();
            return new FighterInput(back | (opponent.IsCrouching ? InputButtons.Down : InputButtons.None));
        }

        // wait for the current move to finish before planning the next thing
        if (self.State is FighterState.Attack or FighterState.HitStun or FighterState.GuardHit
            or FighterState.Fall or FighterState.Down or FighterState.GetUp)
            return FighterInput.None;

        // when the meter lights up, now and then cash it in from close range
        if (self.ReadyForgeMove != null && distance < 120 && _random.NextDouble() < 0.03)
        {
            _queue.Clear();
            return new FighterInput(InputButtons.Forge);
        }

        if (_queue.Count == 0)
            Plan(distance, forward, back, CanThrow(self));

        return new FighterInput(_queue.Dequeue());
    }

    // types the fighter's Meltdown command in, one step per tick, like a player would
    private void QueueMeltdown(Fighter self, InputButtons forward, InputButtons back)
    {
        var command = self.Character.SpecialMoves.FirstOrDefault(m => m.IsMeltdown)?.Commands.FirstOrDefault(c => c.IsSupported);
        if (command == null)
            return;

        var held = InputButtons.None;
        foreach (var step in command.Steps)
        {
            if (step.Direction != 0)
            {
                held = DirectionButtons(step.Direction, forward, back);
                _queue.Enqueue(held);
            }
            else
            {
                _queue.Enqueue(held | step.Buttons);
            }
        }
    }

    // numpad direction relative to facing (6 = forward) -> the buttons to hold
    private static InputButtons DirectionButtons(int direction, InputButtons forward, InputButtons back)
    {
        var buttons = InputButtons.None;
        if (direction is 1 or 2 or 3) buttons |= InputButtons.Down;
        if (direction is 7 or 8 or 9) buttons |= InputButtons.Up;
        if (direction is 3 or 6 or 9) buttons |= forward;
        if (direction is 1 or 4 or 7) buttons |= back;
        return buttons;
    }

    private bool ShouldBlock(Fighter self, Fighter opponent, int distance)
    {
        // a projectile on its way: decide once per projectile
        if (self.ProjectileIncoming && self.State != FighterState.Attack)
        {
            if (!_projectileSeen)
            {
                _projectileSeen = true;
                _blockingProjectile = _random.NextDouble() < BlockChance;
            }
            return _blockingProjectile;
        }
        _projectileSeen = false;

        if (!opponent.IsThreatening || distance > 130 || self.State == FighterState.Attack)
        {
            _lastOpponentStateTime = int.MaxValue;
            return false;
        }

        // decide once per attack, not every tick
        if (opponent.StateTime < _lastOpponentStateTime)
            _blockingThisAttack = _random.NextDouble() < BlockChance;
        _lastOpponentStateTime = opponent.StateTime;

        return _blockingThisAttack;
    }

    // decides once per throw whether to break out (as often as it blocks), then reacts a few ticks in
    private FighterInput TryEscape()
    {
        if (!_caught)
        {
            _caught = true;
            _caughtTicks = 0;
            _escapeOnTick = _random.NextDouble() < BlockChance ? _random.Next(2, Match.EscapeWindow - 1) : 0;
            _queue.Clear();
        }

        _caughtTicks++;
        return _caughtTicks == _escapeOnTick ? new FighterInput(InputButtons.X | InputButtons.A) : FighterInput.None;
    }

    private static bool CanThrow(Fighter self) =>
        self.Character.States.TryGetValue(800, out var state) && state.Grab != null;

    private void Plan(int distance, InputButtons forward, InputButtons back, bool canThrow)
    {
        double roll = _random.NextDouble();

        if (distance > 140)
        {
            if (roll < 0.65) Hold(forward, _random.Next(12, 30));
            else if (roll < 0.8) Dash(forward);
            else JumpIn(forward, InputButtons.B);
        }
        else if (distance > 65)
        {
            if (roll < 0.35) Hold(forward, _random.Next(6, 16));
            else if (roll < 0.55) QuarterCircle(forward, InputButtons.X);
            else if (roll < 0.7) Wait(_random.Next(10, 25));
            else if (roll < 0.82) Hold(back, _random.Next(8, 18));
            else JumpIn(forward, InputButtons.Y);
        }
        else if (canThrow && distance < 45 && roll < 0.18)
        {
            Throw();
        }
        else
        {
            if (roll < 0.6) Attack(forward);
            else if (roll < 0.72) DragonPunch(forward, InputButtons.Y);
            else if (roll < 0.86) Hold(back, _random.Next(8, 20));
            else Hold(InputButtons.Down, _random.Next(8, 20));
        }
    }

    private void Attack(InputButtons forward)
    {
        InputButtons[] options =
        {
            InputButtons.X, InputButtons.Y, InputButtons.A, InputButtons.B,
            InputButtons.Down | InputButtons.X, InputButtons.Down | InputButtons.B
        };
        var pick = options[_random.Next(options.Length)];

        // let go of everything for a tick first so the button counts as a fresh press
        _queue.Enqueue(pick & InputButtons.Down);
        _queue.Enqueue(pick);
        Wait(_random.Next(14, 28));
    }

    private void Throw()
    {
        _queue.Enqueue(InputButtons.None);
        _queue.Enqueue(InputButtons.X | InputButtons.A);
        Wait(_random.Next(20, 30));
    }

    private void QuarterCircle(InputButtons forward, InputButtons button)
    {
        _queue.Enqueue(InputButtons.Down);
        _queue.Enqueue(InputButtons.Down | forward);
        _queue.Enqueue(forward);
        _queue.Enqueue(forward | button);
        Wait(_random.Next(20, 35));
    }

    private void DragonPunch(InputButtons forward, InputButtons button)
    {
        _queue.Enqueue(forward);
        _queue.Enqueue(InputButtons.Down);
        _queue.Enqueue(InputButtons.Down | forward);
        _queue.Enqueue(InputButtons.Down | forward | button);
        Wait(_random.Next(20, 35));
    }

    private void Dash(InputButtons forward)
    {
        _queue.Enqueue(forward);
        _queue.Enqueue(InputButtons.None);
        Hold(forward, _random.Next(10, 20));
    }

    private void JumpIn(InputButtons forward, InputButtons button)
    {
        Hold(InputButtons.Up | forward, 4);
        Wait(14);
        _queue.Enqueue(button);
        Wait(20);
    }

    private void Hold(InputButtons buttons, int ticks)
    {
        for (int i = 0; i < ticks; i++)
            _queue.Enqueue(buttons);
    }

    private void Wait(int ticks) => Hold(InputButtons.None, ticks);
}
