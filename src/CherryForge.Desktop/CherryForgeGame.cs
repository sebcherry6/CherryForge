using CherryForge.Desktop.Input;
using CherryForge.Desktop.Settings;
using CherryForge.Desktop.Screens;
using CherryForge.Desktop.Story;
using CherryForge.Desktop.Survival;
using CherryForge.Eos;
using CherryForge.Net;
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

    // Live Fire: Epic Online Services, started the first time it's needed (it can only start once a run),
    // and the room server, made again whenever its address changes
    private IRoomService? _epic;
    private string? _epicProblem;
    private RelayRoomService? _relay;

    public Assets Assets { get; private set; } = null!;
    public GameSettings Settings { get; } = GameSettings.Load();

    public CherryForgeGame()
    {
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = CanvasWidth,
            PreferredBackBufferHeight = CanvasHeight,
            HardwareModeSwitch = false,
            // the 3D panels of the HUD and menus need a depth buffer, and smoothing along their edges
            PreferredDepthStencilFormat = Microsoft.Xna.Framework.Graphics.DepthFormat.Depth24Stencil8,
            PreferMultiSampling = true
        };
        _graphics.PreparingDeviceSettings += (_, e) =>
            e.GraphicsDeviceInformation.PresentationParameters.MultiSampleCount = 4;

        IsMouseVisible = true;
        Window.TextInput += (_, e) => _input.AddTyped(e.Character);
        IsFixedTimeStep = true;
        TargetElapsedTime = TimeSpan.FromSeconds(1.0 / 60.0);
        Window.Title = "CherryForge";
    }

    protected override void LoadContent()
    {
        _batch = new SpriteBatch(GraphicsDevice);
        Assets = Assets.Load(GraphicsDevice);
        Assets.FighterRenderer.Gore = Settings.Gore;
        ApplyVolumes();
        _screen = new IntroScreen(this);
    }

    protected override void Update(GameTime gameTime)
    {
        _input.Update();
        // Epic does all its work in here, fights included
        _epic?.Update();

        if (_input.Pressed(Keys.F11))
            _graphics.ToggleFullScreen();

        _screen.Update(_input);

        // the music follows whatever screen's up
        var music = Assets.Music;
        if (_screen is IHasMusic scored)
            music.Want(scored.Music, scored.MusicLoops);
        else
            music.Want("menu");
        music.Update((float)gameTime.ElapsedGameTime.TotalSeconds);
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        _screen.Draw(_batch);
        base.Draw(gameTime);
    }

    protected override void UnloadContent()
    {
        _epic?.Dispose();
        _epic = null;
        Assets?.Dispose();
        _batch?.Dispose();
        base.UnloadContent();
    }

    // where Live Fire rooms come from, as the settings say. Epic if it can start, otherwise the room
    // server - and problem says why Epic couldn't.
    public IRoomService LiveFireRooms(out string? problem)
    {
        problem = null;
        if (Settings.LiveFireNetwork == LiveFireNetwork.Epic)
        {
            if (_epic == null && _epicProblem == null)
            {
                _epic = EosRooms.TryCreate(AppContext.BaseDirectory, "1", out var why);
                if (_epic == null)
                    _epicProblem = why;
            }
            if (_epic != null)
                return _epic;
            problem = _epicProblem;
        }
        if (_relay == null || _relayAddress != Settings.LiveFireServer)
        {
            _relay = new RelayRoomService(Settings.LiveFireServer);
            _relayAddress = Settings.LiveFireServer;
        }
        return _relay;
    }

    private string? _relayAddress;

    public void CycleDifficulty(int step)
    {
        int count = Enum.GetValues<CherryForge.Core.Fight.CpuLevel>().Length;
        Settings.Difficulty = (CherryForge.Core.Fight.CpuLevel)(((int)Settings.Difficulty + step + count) % count);
        Settings.Save();
    }

    public void ToggleSimpleInputs(int player)
    {
        if (player == 1)
            Settings.P1SimpleInputs = !Settings.P1SimpleInputs;
        else
            Settings.P2SimpleInputs = !Settings.P2SimpleInputs;
        Settings.Save();
    }

    // Left/Right on the menu's MUSIC and SOUND rows
    public void ChangeVolume(bool music, int step)
    {
        if (music)
            Settings.MusicVolume = Math.Clamp(Settings.MusicVolume + step, 0, 10);
        else
            Settings.SoundVolume = Math.Clamp(Settings.SoundVolume + step, 0, 10);
        Settings.Save();
        ApplyVolumes();
    }

    private void ApplyVolumes()
    {
        Assets.Music.Volume = Settings.MusicVolume / 10f;
        Assets.Sounds.Volume = Settings.SoundVolume / 10f;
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

    // chapter = where to start (0 = the prologue); you can only start from a chapter you've reached
    public void StartStory(int chapter)
    {
        if (Assets.Story == null)
            return;
        Settings.StoryChapter = chapter;
        Settings.Save();
        new StoryRunner(this, Assets.Story).Begin(Math.Min(chapter, StoryChaptersUnlocked - 1));
    }

    // the prologue, plus one more for every chapter finished
    public int StoryChaptersUnlocked =>
        Math.Clamp(Settings.StoryChaptersDone + 1, 1, Math.Max(1, Assets.Story?.Chapters.Count ?? 1));

    public void FinishedStoryChapter(int chapter)
    {
        if (chapter + 1 <= Settings.StoryChaptersDone)
            return;
        Settings.StoryChaptersDone = chapter + 1;
        Settings.Save();
    }

    // the Survival Circuit, climbed as this fighter
    public void StartSurvival(CherryForge.Core.Characters.Character fighter)
    {
        if (Assets.Survival == null)
        {
            _screen = new SceneScreen(this,
                new[] { new CherryForge.Core.Story.ScenePanel("", "", "The Survival Circuit needs content/survival/survival.json.") },
                null, ShowMainMenu);
            return;
        }
        new SurvivalRunner(this, Assets.Survival, fighter).Begin();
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
