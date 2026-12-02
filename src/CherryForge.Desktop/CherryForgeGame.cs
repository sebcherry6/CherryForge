using CherryForge.Desktop.Input;
using CherryForge.Desktop.Settings;
using CherryForge.Desktop.Screens;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace CherryForge.Desktop;

// The MonoGame entry point. Runs at a fixed 60 ticks a second (one Update = one fight tick)
// and hands everything else to the current screen.
public sealed class CherryForgeGame : Game
{
    // the HUD and menus are laid out on a 1280x720 canvas (16:9), scaled to fit the window
    public const int CanvasWidth = 1280;
    public const int CanvasHeight = 720;

    private readonly GraphicsDeviceManager _graphics;
    private readonly InputState _input = new();
    private SpriteBatch _batch = null!;
    private IScreen _screen = null!;

    // remembered so the select screen opens where you left it
    private int _lastArena;
    private GameMode _lastMode = GameMode.VsCpu;

    public Assets Assets { get; private set; } = null!;
    public GameSettings Settings { get; } = GameSettings.Load();

    public CherryForgeGame()
    {
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = CanvasWidth,
            PreferredBackBufferHeight = CanvasHeight,
            HardwareModeSwitch = false
        };

        IsMouseVisible = true;
        IsFixedTimeStep = true;
        TargetElapsedTime = TimeSpan.FromSeconds(1.0 / 60.0);
        Window.Title = "CherryForge";
    }

    protected override void LoadContent()
    {
        _batch = new SpriteBatch(GraphicsDevice);
        Assets = Assets.Load(GraphicsDevice);
        Assets.FighterRenderer.Gore = Settings.Gore;
        _screen = new IntroScreen(this);
    }

    protected override void Update(GameTime gameTime)
    {
        _input.Update();

        if (_input.Pressed(Keys.F11))
            _graphics.ToggleFullScreen();

        _screen.Update(_input);
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        _screen.Draw(_batch);
        base.Draw(gameTime);
    }

    protected override void UnloadContent()
    {
        Assets?.Dispose();
        _batch?.Dispose();
        base.UnloadContent();
    }

    public void ToggleGore()
    {
        Settings.Gore = !Settings.Gore;
        Settings.Save();
        Assets.FighterRenderer.Gore = Settings.Gore;
    }

    public void ShowSelect() => _screen = new SelectScreen(this, _lastArena, _lastMode);

    public void StartFight(int arenaIndex, GameMode mode)
    {
        _lastArena = arenaIndex;
        _lastMode = mode;
        _screen = new FightScreen(this, Assets.Arenas[arenaIndex], arenaIndex, mode);
    }

    // where the 960x720 canvas sits in the window, keeping its shape (black bars if needed)
    public Rectangle CanvasArea()
    {
        var viewport = GraphicsDevice.Viewport;
        float scale = Math.Min(viewport.Width / (float)CanvasWidth, viewport.Height / (float)CanvasHeight);
        int width = (int)(CanvasWidth * scale);
        int height = (int)(CanvasHeight * scale);
        return new Rectangle((viewport.Width - width) / 2, (viewport.Height - height) / 2, width, height);
    }

    // transform for drawing in canvas coordinates
    public Matrix CanvasTransform()
    {
        var area = CanvasArea();
        return Matrix.CreateScale(area.Width / (float)CanvasWidth) * Matrix.CreateTranslation(area.X, area.Y, 0);
    }
}
