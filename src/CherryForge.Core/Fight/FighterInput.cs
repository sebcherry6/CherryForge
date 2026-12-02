namespace CherryForge.Core.Fight;

// MUGEN's buttons: four directions, x/y/z (punches) on the top row, a/b/c (kicks) on the bottom, and start.
// Plus CherryForge's own Forge button, which fires the best meter move the fighter can afford.
[Flags]
public enum InputButtons
{
    None = 0,
    Up = 1 << 0,
    Down = 1 << 1,
    Left = 1 << 2,
    Right = 1 << 3,
    A = 1 << 4,
    B = 1 << 5,
    C = 1 << 6,
    X = 1 << 7,
    Y = 1 << 8,
    Z = 1 << 9,
    Start = 1 << 10,
    Forge = 1 << 11,

    Directions = Up | Down | Left | Right,
    Attacks = A | B | C | X | Y | Z | Start | Forge
}

// What one player is holding this tick. Left/Right are screen directions -
// the fighter turns them into forward/back depending on which way it's facing.
public readonly record struct FighterInput(InputButtons Held)
{
    public static FighterInput None => default;

    public bool IsHeld(InputButtons button) => (Held & button) == button;

    // numpad notation relative to facing: 6 = forward, 4 = back, 2 = down, 8 = up, 5 = nothing
    public int RelativeDirection(int facing)
    {
        bool left = IsHeld(InputButtons.Left);
        bool right = IsHeld(InputButtons.Right);
        bool up = IsHeld(InputButtons.Up);
        bool down = IsHeld(InputButtons.Down);

        // left + right together cancel out, same for up + down
        int horizontal = left == right ? 0 : (right ? 1 : -1) * facing;
        int vertical = up == down ? 0 : (up ? 1 : -1);

        return 5 + horizontal + vertical * 3;
    }
}
