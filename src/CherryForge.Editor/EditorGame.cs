using CherryForge.Core.Air;
using CherryForge.Core.Editing;
using CherryForge.Desktop.Graphics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace CherryForge.Editor;

// The hitbox editor. Step through a fighter's animations frame by frame and draw the boxes:
// blue hurt boxes (where they can be hit) and red hit boxes (what hits the opponent).
// Everything is saved straight back into fighter.json. The keys are listed on the right of the window.
public sealed partial class EditorGame : Game
{
    private const int ListWidth = 240;
    private const int InfoWidth = 320;
    private const int StripHeight = 96;
    private const int RowHeight = 24;
    private const int MaxUndo = 200;

    private enum DragMode { None, Draw, Move, Resize, Pan }

    private readonly GraphicsDeviceManager _graphics;
    private readonly string _path;

    private FighterDocument _document = null!;
    private IReadOnlyList<string> _animations = Array.Empty<string>();
    private SpriteBatch _batch = null!;
    private Primitives _primitives = null!;
    private BitmapFont _font = null!;
    private readonly Dictionary<string, Texture2D?> _textures = new();

    // what's being edited
    private int _animation;
    private int _frame;
    private BoxKind _kind = BoxKind.Hurt;
    private int _selected = -1;

    // the view
    private float _zoom = 3f;
    private Vector2 _pan;
    private int _listScroll;
    private bool _onionSkin = true;
    private bool _playing;
    private int _playTime;

    // mouse dragging
    private DragMode _drag;
    private BoxHandle _handle;
    private Point _dragStart;
    private Vector2 _panStart;
    private ClsnBox _boxAtStart;
    private List<ClsnBox> _working = new();
    private string? _beforeDrag;
    private bool _dragChanged;

    private readonly List<string> _undo = new();
    private readonly List<string> _redo = new();
    private (List<ClsnBox> Hurt, List<ClsnBox> Hit)? _clipboard;

    private string _status = "";
    private int _statusTime;
    private int _quitArmed;

    private KeyboardState _keys, _lastKeys;
    private MouseState _mouse, _lastMouse;

    public EditorGame(string path)
    {
        _path = path;
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = 1280,
            PreferredBackBufferHeight = 760
        };
        IsMouseVisible = true;
        Window.AllowUserResizing = true;
        Window.ClientSizeChanged += (_, _) =>
        {
            // ApplyChanges can fire this event again, so only act when the size really changed
            int width = Math.Max(960, Window.ClientBounds.Width);
            int height = Math.Max(600, Window.ClientBounds.Height);
            if (width == _graphics.PreferredBackBufferWidth && height == _graphics.PreferredBackBufferHeight)
                return;

            _graphics.PreferredBackBufferWidth = width;
            _graphics.PreferredBackBufferHeight = height;
            _graphics.ApplyChanges();
        };
    }

    protected override void LoadContent()
    {
        _batch = new SpriteBatch(GraphicsDevice);
        _primitives = new Primitives(GraphicsDevice);
        _font = BitmapFont.Load(GraphicsDevice, Path.Combine(AppContext.BaseDirectory, "content", "fonts", "inter-bold-20"));

        _document = FighterDocument.Load(_path);
        _animations = _document.AnimationNames;
        UpdateTitle();

        if (_document.HasComments)
            Say("This fighter.json has comments - saving removes them (the original is kept as fighter.json.bak)", 600);
    }

    protected override void UnloadContent()
    {
        foreach (var texture in _textures.Values)
            texture?.Dispose();
        _primitives?.Dispose();
        _font?.Dispose();
        _batch?.Dispose();
        base.UnloadContent();
    }

    // ---- what's on screen right now ---------------------------------------------------

    private string Animation => _animations.Count > 0 ? _animations[_animation] : "";

    private int FrameCount => _animations.Count > 0 ? _document.FrameCount(Animation) : 0;

    private bool HasFrame => FrameCount > 0;

    private FrameBoxes CurrentBoxes(BoxKind kind) => _document.Boxes(Animation, _frame, kind);

    // ---- layout ----------------------------------------------------------------------

    private Rectangle Screen => GraphicsDevice.Viewport.Bounds;

    private Rectangle ListArea => new(0, 0, ListWidth, Screen.Height);

    private Rectangle InfoArea => new(Screen.Width - InfoWidth, 0, InfoWidth, Screen.Height);

    private Rectangle StripArea => new(ListWidth, Screen.Height - StripHeight, Screen.Width - ListWidth - InfoWidth, StripHeight);

    private Rectangle CanvasArea => new(ListWidth, 0, Screen.Width - ListWidth - InfoWidth, Screen.Height - StripHeight);

    // the fighter's position (between the feet, on the floor) on screen
    private Vector2 Origin => new Vector2(CanvasArea.Center.X, CanvasArea.Y + CanvasArea.Height * 0.8f) + _pan;

    private Vector2 ToWorld(Point screen) => (screen.ToVector2() - Origin) / _zoom;

    private Point ToWorldPixel(Point screen)
    {
        var world = ToWorld(screen);
        return new Point((int)MathF.Round(world.X), (int)MathF.Round(world.Y));
    }

    // ---- update ----------------------------------------------------------------------

    protected override void Update(GameTime gameTime)
    {
        _lastKeys = _keys;
        _lastMouse = _mouse;
        _keys = Keyboard.GetState();
        _mouse = Mouse.GetState();

        if (_statusTime > 0)
            _statusTime--;
        if (_quitArmed > 0)
            _quitArmed--;

        if (IsActive)
        {
            HandleKeys();
            HandleMouse();
        }

        if (_playing && HasFrame)
            Play();

        base.Update(gameTime);
    }

    private bool Pressed(Keys key) => _keys.IsKeyDown(key) && _lastKeys.IsKeyUp(key);

    private bool Ctrl => _keys.IsKeyDown(Keys.LeftControl) || _keys.IsKeyDown(Keys.RightControl);

    private bool Shift => _keys.IsKeyDown(Keys.LeftShift) || _keys.IsKeyDown(Keys.RightShift);

    private void HandleKeys()
    {
        if (Pressed(Keys.Escape))
        {
            if (!_document.IsDirty || _quitArmed > 0)
                Exit();
            else
            {
                _quitArmed = 180;
                Say("Unsaved changes! Ctrl+S saves, Esc again quits without saving", 180);
            }
            return;
        }

        if (Ctrl)
        {
            if (Pressed(Keys.S)) Save();
            if (Pressed(Keys.Z)) { if (Shift) Redo(); else Undo(); }
            if (Pressed(Keys.Y)) Redo();
            if (Pressed(Keys.C)) Copy();
            if (Pressed(Keys.V)) Paste();
            if (Pressed(Keys.D)) MakeDefault();
            return;
        }

        if (Shift && _selected >= 0)
        {
            // shift + arrows nudges the selected box a pixel at a time
            if (Pressed(Keys.Left)) Nudge(-1, 0);
            if (Pressed(Keys.Right)) Nudge(1, 0);
            if (Pressed(Keys.Up)) Nudge(0, -1);
            if (Pressed(Keys.Down)) Nudge(0, 1);
            return;
        }

        if (Pressed(Keys.Up)) ChooseAnimation(_animation - 1);
        if (Pressed(Keys.Down)) ChooseAnimation(_animation + 1);
        if (Pressed(Keys.PageUp)) ChooseAnimation(_animation - 10);
        if (Pressed(Keys.PageDown)) ChooseAnimation(_animation + 10);
        if (Pressed(Keys.Left)) ChooseFrame(_frame - 1);
        if (Pressed(Keys.Right)) ChooseFrame(_frame + 1);

        if (Pressed(Keys.Space))
        {
            _playing = !_playing;
            _playTime = 0;
            _selected = -1;
        }

        if (Pressed(Keys.Tab)) ChooseKind(_kind == BoxKind.Hurt ? BoxKind.Hit : BoxKind.Hurt);
        if (Pressed(Keys.D1) || Pressed(Keys.NumPad1)) ChooseKind(BoxKind.Hurt);
        if (Pressed(Keys.D2) || Pressed(Keys.NumPad2)) ChooseKind(BoxKind.Hit);

        if (Pressed(Keys.Delete) || Pressed(Keys.Back)) DeleteSelected();
        if (Pressed(Keys.I)) Inherit();
        if (Pressed(Keys.OemPlus) || Pressed(Keys.Add)) ChangeTicks(1);
        if (Pressed(Keys.OemMinus) || Pressed(Keys.Subtract)) ChangeTicks(-1);
        if (Pressed(Keys.O)) _onionSkin = !_onionSkin;
        if (Pressed(Keys.F))
        {
            _zoom = 3f;
            _pan = Vector2.Zero;
        }
    }

    private void HandleMouse()
    {
        var position = _mouse.Position;
        int wheel = _mouse.ScrollWheelValue - _lastMouse.ScrollWheelValue;

        if (wheel != 0)
        {
            if (CanvasArea.Contains(position))
                _zoom = Math.Clamp(_zoom * MathF.Pow(1.25f, wheel / 120f), 1f, 12f);
            else if (ListArea.Contains(position))
                _listScroll = Math.Clamp(_listScroll - wheel / 40, 0, Math.Max(0, _animations.Count - 1));
        }

        bool leftDown = _mouse.LeftButton == ButtonState.Pressed;
        bool leftClicked = leftDown && _lastMouse.LeftButton == ButtonState.Released;
        bool panDown = _mouse.RightButton == ButtonState.Pressed || _mouse.MiddleButton == ButtonState.Pressed;
        bool panClicked = panDown && _lastMouse.RightButton == ButtonState.Released && _lastMouse.MiddleButton == ButtonState.Released;

        if (_drag == DragMode.None)
        {
            if (leftClicked)
            {
                if (ListArea.Contains(position))
                    ClickList(position);
                else if (StripArea.Contains(position))
                    ClickStrip(position);
                else if (CanvasArea.Contains(position) && HasFrame)
                    StartDrag(position);
            }
            else if (panClicked && CanvasArea.Contains(position))
            {
                _drag = DragMode.Pan;
                _dragStart = position;
                _panStart = _pan;
            }
            return;
        }

        if (_drag == DragMode.Pan)
        {
            _pan = _panStart + (position - _dragStart).ToVector2();
            if (!panDown)
                _drag = DragMode.None;
            return;
        }

        if (leftDown)
            ContinueDrag(position);
        else
            FinishDrag();
    }

    private void ClickList(Point position)
    {
        int row = (position.Y - 48) / RowHeight + _listScroll;
        if (position.Y >= 48 && row >= 0 && row < _animations.Count)
            ChooseAnimation(row);
    }

    private void ClickStrip(Point position)
    {
        int cell = (position.X - StripArea.X - 8) / StripCellWidth + StripFirstFrame;
        if (cell >= 0 && cell < FrameCount)
            ChooseFrame(cell);
    }

    // ---- dragging boxes ----------------------------------------------------------------

    private void StartDrag(Point position)
    {
        _playing = false;
        var world = ToWorld(position);
        float reach = 6f / _zoom;

        _beforeDrag = _document.Snapshot();
        _dragChanged = false;
        _dragStart = ToWorldPixel(position);

        // a corner of the selected box: resize it
        var boxes = CurrentBoxes(_kind).Boxes;
        if (_selected >= 0 && _selected < boxes.Count)
        {
            var handle = BoxTools.HandleAt(boxes[_selected], world.X, world.Y, reach);
            if (handle is not (BoxHandle.None or BoxHandle.Body))
            {
                BeginEditing(boxes, DragMode.Resize, handle);
                return;
            }
        }

        // a box of the kind being edited, then one of the other kind: pick it up
        int found = BoxTools.Find(boxes, world.X, world.Y);
        if (found < 0)
        {
            var other = _kind == BoxKind.Hurt ? BoxKind.Hit : BoxKind.Hurt;
            var otherBoxes = CurrentBoxes(other).Boxes;
            found = BoxTools.Find(otherBoxes, world.X, world.Y);
            if (found >= 0)
            {
                _kind = other;
                boxes = otherBoxes;
            }
        }

        if (found >= 0)
        {
            _selected = found;
            BeginEditing(boxes, DragMode.Move, BoxHandle.Body);
            return;
        }

        // empty space: draw a new box
        _selected = -1;
        BeginEditing(boxes, DragMode.Draw, BoxHandle.None);
    }

    private void BeginEditing(IReadOnlyList<ClsnBox> boxes, DragMode mode, BoxHandle handle)
    {
        _working = boxes.ToList();
        _drag = mode;
        _handle = handle;
        if (_selected >= 0)
            _boxAtStart = _working[_selected];
    }

    private void ContinueDrag(Point position)
    {
        var now = ToWorldPixel(position);

        switch (_drag)
        {
            case DragMode.Move:
                var moved = BoxTools.Move(_boxAtStart, now.X - _dragStart.X, now.Y - _dragStart.Y);
                if (moved != _working[_selected])
                    ReplaceSelected(moved);
                break;

            case DragMode.Resize:
                var resized = BoxTools.DragCorner(_boxAtStart, _handle, now.X, now.Y);
                if (resized != _working[_selected])
                    ReplaceSelected(resized);
                break;

            case DragMode.Draw:
                // the box only appears once it's at least 2x2, so a stray click doesn't add one
                var drawn = ClsnBox.FromCorners(_dragStart.X, _dragStart.Y, now.X, now.Y);
                if (drawn.Right - drawn.Left < 2 || drawn.Bottom - drawn.Top < 2)
                    break;
                if (_selected < 0)
                {
                    _working.Add(drawn);
                    _selected = _working.Count - 1;
                    WriteWorking();
                }
                else if (drawn != _working[_selected])
                    ReplaceSelected(drawn);
                break;
        }
    }

    private void ReplaceSelected(ClsnBox box)
    {
        _working[_selected] = box;
        WriteWorking();
    }

    private void WriteWorking()
    {
        _document.SetBoxes(Animation, _frame, _kind, _working);
        _dragChanged = true;
    }

    private void FinishDrag()
    {
        if (_dragChanged && _beforeDrag != null)
            Remember(_beforeDrag);

        _drag = DragMode.None;
        _beforeDrag = null;
        UpdateTitle();
    }

    // ---- editing commands --------------------------------------------------------------

    // every change goes through here so it can be undone
    private void Edit(string description, Action change)
    {
        if (!HasFrame)
            return;

        var before = _document.Snapshot();
        change();
        Remember(before);
        Say(description);
        UpdateTitle();
    }

    private void Remember(string before)
    {
        _undo.Add(before);
        if (_undo.Count > MaxUndo)
            _undo.RemoveAt(0);
        _redo.Clear();
    }

    private void Nudge(int dx, int dy)
    {
        var boxes = CurrentBoxes(_kind).Boxes.ToList();
        if (_selected < 0 || _selected >= boxes.Count)
            return;

        boxes[_selected] = BoxTools.Move(boxes[_selected], dx, dy);
        Edit("Moved the box", () => _document.SetBoxes(Animation, _frame, _kind, boxes));
    }

    private void DeleteSelected()
    {
        var boxes = CurrentBoxes(_kind).Boxes.ToList();
        if (_selected < 0 || _selected >= boxes.Count)
            return;

        boxes.RemoveAt(_selected);
        _selected = -1;
        Edit("Deleted the box", () => _document.SetBoxes(Animation, _frame, _kind, boxes));
    }

    private void Inherit()
    {
        if (!HasFrame || CurrentBoxes(_kind).Inherited)
            return;

        _selected = -1;
        Edit($"Frame {_frame + 1} uses the animation's {KindName(_kind)} boxes again",
            () => _document.InheritBoxes(Animation, _frame, _kind));
    }

    private void MakeDefault()
    {
        _selected = -1;
        Edit($"These {KindName(_kind)} boxes are now the default for \"{Animation}\"",
            () => _document.MakeDefault(Animation, _frame, _kind));
    }

    private void Copy()
    {
        if (!HasFrame)
            return;

        _clipboard = (CurrentBoxes(BoxKind.Hurt).Boxes.ToList(), CurrentBoxes(BoxKind.Hit).Boxes.ToList());
        Say($"Copied frame {_frame + 1}'s boxes");
    }

    private void Paste()
    {
        if (_clipboard is not { } clip)
            return;

        _selected = -1;
        Edit($"Pasted the boxes onto frame {_frame + 1}", () =>
        {
            _document.SetBoxes(Animation, _frame, BoxKind.Hurt, clip.Hurt);
            _document.SetBoxes(Animation, _frame, BoxKind.Hit, clip.Hit);
        });
    }

    // -1 means "hold forever", so going down from 1 skips 0 and lands there
    private void ChangeTicks(int change)
    {
        if (!HasFrame)
            return;

        int ticks = _document.Frame(Animation, _frame).Ticks;
        int next = ticks == -1 ? (change > 0 ? 1 : -1) : ticks + change;
        if (next == 0)
            next = -1;
        if (next == ticks)
            return;

        Edit(next == -1 ? "Frame holds forever" : $"Frame shows for {next} ticks",
            () => _document.SetTicks(Animation, _frame, next));
    }

    private void Undo()
    {
        if (_undo.Count == 0)
            return;

        _redo.Add(_document.Snapshot());
        _document.Restore(_undo[^1]);
        _undo.RemoveAt(_undo.Count - 1);
        AfterHistoryChange("Undone");
    }

    private void Redo()
    {
        if (_redo.Count == 0)
            return;

        _undo.Add(_document.Snapshot());
        _document.Restore(_redo[^1]);
        _redo.RemoveAt(_redo.Count - 1);
        AfterHistoryChange("Redone");
    }

    private void AfterHistoryChange(string message)
    {
        _animations = _document.AnimationNames;
        _selected = -1;
        ChooseAnimation(_animation, keepFrame: true);
        Say(message);
        UpdateTitle();
    }

    private void Save()
    {
        try
        {
            _document.Save();
            Say("Saved " + Path.GetFileName(_document.FilePath));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Say("Couldn't save: " + e.Message, 400);
        }
        UpdateTitle();
    }

    // ---- moving around -------------------------------------------------------------------

    private void ChooseAnimation(int index, bool keepFrame = false)
    {
        if (_animations.Count == 0)
            return;

        _animation = (index % _animations.Count + _animations.Count) % _animations.Count;
        _frame = keepFrame ? Math.Clamp(_frame, 0, Math.Max(0, FrameCount - 1)) : 0;
        _selected = -1;
        _playTime = 0;

        // keep the chosen animation visible in the list
        int visibleRows = (ListArea.Height - 60) / RowHeight;
        if (_animation < _listScroll)
            _listScroll = _animation;
        else if (_animation >= _listScroll + visibleRows)
            _listScroll = _animation - visibleRows + 1;
    }

    private void ChooseFrame(int index)
    {
        if (!HasFrame)
            return;

        _frame = (index % FrameCount + FrameCount) % FrameCount;
        _selected = -1;
        _playTime = 0;
    }

    private void ChooseKind(BoxKind kind)
    {
        _kind = kind;
        _selected = -1;
    }

    // plays the animation at game speed, looping back to its loop start like the game does
    private void Play()
    {
        _playTime++;
        int ticks = _document.Frame(Animation, _frame).Ticks;
        if (ticks < 0 || _playTime < ticks)
            return;

        _playTime = 0;
        _frame = _frame + 1 < FrameCount ? _frame + 1 : _document.LoopStart(Animation);
    }

    private void Say(string message, int ticks = 150)
    {
        _status = message;
        _statusTime = ticks;
    }

    private void UpdateTitle() =>
        Window.Title = $"CherryForge hitbox editor - {_document.Name}{(_document.IsDirty ? " *" : "")}";

    private static string KindName(BoxKind kind) => kind == BoxKind.Hurt ? "hurt" : "hit";

    private Texture2D? Texture(string file)
    {
        if (_textures.TryGetValue(file, out var texture))
            return texture;

        texture = File.Exists(file) ? TextureLoader.LoadPng(GraphicsDevice, file) : null;
        _textures[file] = texture;
        return texture;
    }
}
