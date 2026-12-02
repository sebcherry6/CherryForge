using CherryForge.Desktop.Input;
using CherryForge.Desktop.Settings;
using CherryForge.Desktop.Screens;
using CherryForge.Desktop.Story;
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

    // remembered so the menus open where you left them
    private int _lastArena;
    private GameMode _lastMode = GameMode.VsCpu;
    private MatchSetup? _lastSetup;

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

    // title -> main menu -> character select -> arena select -> fight -> back to character select

    public void ShowMainMenu() => _screen = new MainMenuScreen(this, _lastMode);

    // for the story, which moves between scenes and fights itself
    public void ShowScreen(IScreen screen) => _screen = screen;

    public void StartStory()
    {
        if (Assets.Story != null)
            new StoryRunner(this, Assets.Story).Begin();
    }

    public void ShowCharacterSelect(GameMode mode)
    {
        _lastMode = mode;
        _screen = new CharacterSelectScreen(this, mode, _lastSetup?.Mode == mode ? _lastSetup : null);
    }

    public void ShowArenaSelect(MatchSetup setup)
    {
        _lastSetup = setup;
        _screen = new ArenaSelectScreen(this, setup, _lastArena);
    }

    public void StartFight(MatchSetup setup, int arenaIndex)
    {
        _lastSetup = setup;
        _lastArena = arenaIndex;
        _screen = new FightScreen(this, setup, Assets.Arenas[arenaIndex], arenaIndex);
    }

    // where the 1280x720 canvas sits in the window, keeping its shape (black bars if needed)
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
