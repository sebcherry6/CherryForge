using CherryForge.Core.Fight;
using Microsoft.Xna.Framework.Input;

namespace CherryForge.Desktop.Input;

// Which keys a player uses. MUGEN's layout: x y z (punches) on the top row, a b c (kicks) below,
// plus the Forge button for meter moves.
public sealed record KeyboardLayout(
    Keys Up, Keys Down, Keys Left, Keys Right,
    Keys X, Keys Y, Keys Z,
    Keys A, Keys B, Keys C,
    Keys Start, Keys Forge)
{
    public static readonly KeyboardLayout PlayerOne = new(
        Keys.W, Keys.S, Keys.A, Keys.D,
        Keys.U, Keys.I, Keys.O,
        Keys.J, Keys.K, Keys.L,
        Keys.Space, Keys.H);

    public static readonly KeyboardLayout PlayerTwo = new(
        Keys.Up, Keys.Down, Keys.Left, Keys.Right,
        Keys.NumPad4, Keys.NumPad5, Keys.NumPad6,
        Keys.NumPad1, Keys.NumPad2, Keys.NumPad3,
        Keys.NumPad0, Keys.NumPad8);
}

// Reads a player's keyboard keys and gamepad into a FighterInput.
public static class PlayerControls
{
    private const float StickThreshold = 0.5f;

    public static FighterInput Read(KeyboardState keys, GamePadState pad, KeyboardLayout layout)
    {
        var held = InputButtons.None;

        void Key(Keys key, InputButtons button)
        {
            if (keys.IsKeyDown(key))
                held |= button;
        }

        Key(layout.Up, InputButtons.Up);
        Key(layout.Down, InputButtons.Down);
        Key(layout.Left, InputButtons.Left);
        Key(layout.Right, InputButtons.Right);
        Key(layout.X, InputButtons.X);
        Key(layout.Y, InputButtons.Y);
        Key(layout.Z, InputButtons.Z);
        Key(layout.A, InputButtons.A);
        Key(layout.B, InputButtons.B);
        Key(layout.C, InputButtons.C);
        Key(layout.Start, InputButtons.Start);
        Key(layout.Forge, InputButtons.Forge);

        if (pad.IsConnected)
            held |= ReadPad(pad);

        return new FighterInput(held);
    }

    // face buttons: X/Y = punches, A/B = kicks, shoulders = z and c, either trigger = Forge
    private static InputButtons ReadPad(GamePadState pad)
    {
        var held = InputButtons.None;
        var stick = pad.ThumbSticks.Left;

        if (pad.DPad.Up == ButtonState.Pressed || stick.Y > StickThreshold) held |= InputButtons.Up;
        if (pad.DPad.Down == ButtonState.Pressed || stick.Y < -StickThreshold) held |= InputButtons.Down;
        if (pad.DPad.Left == ButtonState.Pressed || stick.X < -StickThreshold) held |= InputButtons.Left;
        if (pad.DPad.Right == ButtonState.Pressed || stick.X > StickThreshold) held |= InputButtons.Right;

        if (pad.IsButtonDown(Buttons.X)) held |= InputButtons.X;
        if (pad.IsButtonDown(Buttons.Y)) held |= InputButtons.Y;
        if (pad.IsButtonDown(Buttons.RightShoulder)) held |= InputButtons.Z;
        if (pad.IsButtonDown(Buttons.A)) held |= InputButtons.A;
        if (pad.IsButtonDown(Buttons.B)) held |= InputButtons.B;
        if (pad.IsButtonDown(Buttons.LeftShoulder)) held |= InputButtons.C;
        if (pad.IsButtonDown(Buttons.Start)) held |= InputButtons.Start;
        if (pad.Triggers.Right > 0.5f || pad.Triggers.Left > 0.5f) held |= InputButtons.Forge;

        return held;
    }
}
