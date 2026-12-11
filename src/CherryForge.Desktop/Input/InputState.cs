using Microsoft.Xna.Framework.Input;

namespace CherryForge.Desktop.Input;

// Keyboard and the first two gamepads, this tick and last tick, so menus can tell "just pressed" from "held".
public sealed class InputState
{
    private const int PadCount = 2;

    private KeyboardState _keys;
    private KeyboardState _previousKeys;
    private readonly GamePadState[] _pads = new GamePadState[PadCount];
    private readonly GamePadState[] _previousPads = new GamePadState[PadCount];

    public KeyboardState Keyboard => _keys;

    // the characters typed since last tick (the window's text input, so it follows the keyboard layout),
    // for the few places that take typing: a room code, a server address, your name
    private readonly System.Text.StringBuilder _typing = new();
    public string Typed { get; private set; } = "";

    public void AddTyped(char c)
    {
        if (c >= ' ' && c < 127)
            _typing.Append(c);
    }

    public GamePadState Pad(int index) => _pads[index];

    public void Update()
    {
        _previousKeys = _keys;
        _keys = Microsoft.Xna.Framework.Input.Keyboard.GetState();
        Typed = _typing.ToString();
        _typing.Clear();

        for (int i = 0; i < PadCount; i++)
        {
            _previousPads[i] = _pads[i];
            _pads[i] = GamePad.GetState(i);
        }
    }

    public bool Pressed(Keys key) => _keys.IsKeyDown(key) && _previousKeys.IsKeyUp(key);

    public bool Pressed(int pad, Buttons button) =>
        _pads[pad].IsButtonDown(button) && _previousPads[pad].IsButtonUp(button);

    // menu shortcuts - arrows or WASD, or either gamepad
    public bool MenuLeft => Pressed(Keys.Left) || Pressed(Keys.A) || AnyPad(Buttons.DPadLeft) || AnyPad(Buttons.LeftThumbstickLeft);
    public bool MenuRight => Pressed(Keys.Right) || Pressed(Keys.D) || AnyPad(Buttons.DPadRight) || AnyPad(Buttons.LeftThumbstickRight);
    public bool MenuUp => Pressed(Keys.Up) || Pressed(Keys.W) || AnyPad(Buttons.DPadUp) || AnyPad(Buttons.LeftThumbstickUp);
    public bool MenuDown => Pressed(Keys.Down) || Pressed(Keys.S) || AnyPad(Buttons.DPadDown) || AnyPad(Buttons.LeftThumbstickDown);
    public bool Confirm => Pressed(Keys.Enter) || AnyPad(Buttons.A) || AnyPad(Buttons.Start);
    public bool Back => Pressed(Keys.Escape) || AnyPad(Buttons.Back);

    private bool AnyPad(Buttons button)
    {
        for (int i = 0; i < PadCount; i++)
        {
            if (Pressed(i, button))
                return true;
        }
        return false;
    }
}
