using Microsoft.Xna.Framework.Input;

namespace CherryForge.Desktop.Input;

// One player's menu buttons this tick, so P1 and P2 can move their own cursors on the select screens.
//   move    - their fight directions (WASD / arrows) or their pad's d-pad and stick
//   confirm - light punch (U / NumPad 4) or pad A, plus Enter for P1
//   back    - light kick (J / NumPad 1) or pad B, plus Esc for P1
public readonly record struct MenuInput(bool Left, bool Right, bool Up, bool Down, bool Confirm, bool Back)
{
    public static MenuInput ForPlayer(InputState input, int player)
    {
        var keys = player == 1 ? KeyboardLayout.PlayerOne : KeyboardLayout.PlayerTwo;
        int pad = player - 1;

        bool Key(Keys key) => input.Pressed(key);
        bool Pad(Buttons button) => input.Pressed(pad, button);

        return new MenuInput(
            Key(keys.Left) || Pad(Buttons.DPadLeft) || Pad(Buttons.LeftThumbstickLeft),
            Key(keys.Right) || Pad(Buttons.DPadRight) || Pad(Buttons.LeftThumbstickRight),
            Key(keys.Up) || Pad(Buttons.DPadUp) || Pad(Buttons.LeftThumbstickUp),
            Key(keys.Down) || Pad(Buttons.DPadDown) || Pad(Buttons.LeftThumbstickDown),
            Key(keys.X) || Pad(Buttons.A) || Pad(Buttons.Start) || (player == 1 && Key(Keys.Enter)),
            Key(keys.A) || Pad(Buttons.B) || Pad(Buttons.Back) || (player == 1 && Key(Keys.Escape)));
    }
}
