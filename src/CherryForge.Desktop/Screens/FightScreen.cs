using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Desktop.Graphics;
using CherryForge.Desktop.Input;
using CherryForge.Desktop.Story;
using CherryForge.Net;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace CherryForge.Desktop.Screens;

// The fight itself: reads input, ticks the Match, plays sounds and sparks, draws everything.
//   F1 = collision boxes and state info, F4 = live lit fighters or baked sprites, P = pause, F5 = restart,
//   Esc = back to fighter select
// The same screen plays a Live Fire fight (through RollbackSession), watches someone else's (through
// SpectatorSession) and plays back a saved replay. Finished fights outside the story and the Combat Lab
// are saved as replays.
// In the Combat Lab (GameMode.Training) P2 is a dummy: F2 changes what it does, F3 keeps both meters full.
public sealed class FightScreen : IScreen, IHasMusic
{
    private readonly CherryForgeGame _game;
    private readonly Assets _assets;
    private readonly Arena _arena;
    private readonly int _arenaIndex;
    private readonly MatchSetup _setup;
    private readonly StoryFight? _story;
    private bool _storyFinished;
    private readonly Match _match;
    private readonly CpuController? _p1Cpu;
    private readonly CpuController? _p2Cpu;

    // Combat Lab only
    private readonly DummyController? _dummy;
    private readonly FrameDataTracker? _frames;
    private readonly CombatLabPanel? _labPanel;
    private readonly HitSparks _sparks = new();
    // the arena answering the fight: dust, debris, sparks, steam, stuttering lights (just for show)
    private readonly ArenaReactions _reactions = new();
    private readonly FightFx _fx = new();
    private readonly HudRenderer _hud;

    private long _tick;
    private int _shake;

    // big words that flash up for a moment ("COUNTER")
    private string _callout = "";
    private int _calloutTime;
    // the pause menu, while it's open
    private PauseMenu? _pause;
    private bool _paused => _pause != null;
    private bool _showDebug;

    // Live Fire: the rollback session running the fight with the other player, and the lobby to go back to
    private readonly OnlineFight? _online;
    private readonly RollbackSession? _net;
    private int _leaveArmed;          // Esc once arms leaving, Esc again leaves
    private string _netProblem = "";

    // watching: someone else's online fight, or a saved replay
    private readonly WatchFight? _watchFight;
    private readonly SpectatorSession? _watching;
    private readonly SpectatorFeed? _feed;      // online P1 sending the fight out to everyone watching
    private readonly ReplayPlayback? _playback;
    private readonly (InputButtons P1, InputButtons P2)[]? _playFrames;
    private int _playFrame;
    private bool _playPaused;

    // the replay being recorded, and how far the online fight's been written into it
    private readonly ReplayRecorder? _recorder;
    private int _recordedUpTo = -1;
    private bool _replaySaved;

    // story = null for a Grudge Match; set when the fight is part of The Protocol
    public FightScreen(CherryForgeGame game, MatchSetup setup, Arena arena, int arenaIndex, StoryFight? story = null,
        OnlineFight? online = null, WatchFight? watch = null, ReplayPlayback? replay = null)
    {
        _online = online;
        _watchFight = watch;
        _playback = replay;
        _story = story;
        _game = game;
        _assets = game.Assets;
        _arena = arena;
        _reactions.SetArena(arena.Id, arena.Stage.CameraBoundRight + 420f);
        _arenaIndex = arenaIndex;
        _setup = setup;
        _hud = new HudRenderer(_assets.Metal, _assets.SmallFont, _assets.BigFont);
        _hud.KiColour = fighter => _fx.KiColour(fighter.Character);

        var p1 = new Fighter(setup.P1, playerNumber: 1, paletteNumber: setup.P1Palette);
        var p2 = new Fighter(setup.P2, playerNumber: 2, paletteNumber: setup.P2Palette);
        bool training = setup.Mode == GameMode.Training;
        _match = new Match(arena.Stage, p1, p2, training ? MatchRules.CombatLab : story?.Rules);
        // load the 3D models now - loading them on the first frame of the fight makes it stutter
        _assets.Models.Preload(p1);
        _assets.Models.Preload(p2);

        // simple inputs only matter for a person's side; the CPU types motions
        var settings = game.Settings;
        p1.SimpleInputs = setup.Mode != GameMode.Watch && settings.P1SimpleInputs;
        p2.SimpleInputs = setup.Mode == GameMode.VsHuman && settings.P2SimpleInputs;

        // online, both machines have to agree on everything the fight uses - including each side's simple inputs
        if (online != null)
        {
            p1.SimpleInputs = online.P1Simple;
            p2.SimpleInputs = online.P2Simple;
            _net = new RollbackSession(_match, online.Link, online.LocalPlayer, online.Fight);
            _hud.Title = $"{online.P1Name}  VS  {online.P2Name}";
            _hud.MatchOverHint = online.Tournament ? "Press Enter to go back to the bracket" : "Press Enter for a rematch";
            if (online.LocalPlayer == 1 && online.Watchers != null)
                _feed = new SpectatorFeed(online.Fight);
        }
        if (watch != null)
        {
            p1.SimpleInputs = watch.P1Simple;
            p2.SimpleInputs = watch.P2Simple;
            _watching = new SpectatorSession(_match, watch.Feed, watch.Match);
            _hud.Title = $"{watch.P1Name}  VS  {watch.P2Name}";
            _hud.MatchOverHint = "Back to the room in a moment";
        }
        if (replay != null)
        {
            p1.SimpleInputs = replay.Replay.P1Simple;
            p2.SimpleInputs = replay.Replay.P2Simple;
            _playFrames = replay.Replay.Frames();
            _hud.Title = $"REPLAY   {replay.Replay.P1Name ?? setup.P1.DisplayName}  VS  {replay.Replay.P2Name ?? setup.P2.DisplayName}";
            _hud.MatchOverHint = "Enter to watch again, Esc to go back";
        }
        // everything else that isn't the story or the Combat Lab gets saved to watch again
        else if (story == null && !training && watch == null)
            _recorder = new ReplayRecorder();

        var level = settings.Difficulty;
        if (setup.Mode == GameMode.Watch)
            _p1Cpu = CpuController.For(level, seed: 11);
        if (training)
        {
            _dummy = new DummyController();
            _frames = new FrameDataTracker();
            _labPanel = new CombatLabPanel(_assets.Primitives, _assets.SmallFont);
            _showDebug = true;
        }
        else if (setup.Mode != GameMode.VsHuman)
        {
            _p2Cpu = new CpuController(seed: 22)
            {
                Level = level,
                BlockChance = story != null ? CpuController.Adjust(story.BlockChance, level) : CpuController.BlockChanceFor(level)
            };
        }

        if (story != null)
        {
            _hud.Title = story.Title;
            _hud.MatchOverHint = "Press Enter to continue";
        }
    }

    public void Update(InputState input)
    {
        if (_net != null)
        {
            UpdateOnline(input);
            return;
        }
        if (_watching != null)
        {
            UpdateWatching(input);
            return;
        }
        if (_playFrames != null)
        {
            UpdatePlayback(input);
            return;
        }

        if (_pause != null)
        {
            switch (_pause.Update(input))
            {
                case PauseChoice.Resume:
                    _pause = null;
                    break;
                case PauseChoice.Restart:
                    Restart();
                    break;
                case PauseChoice.Quit:
                    Leave();
                    break;
            }
            return;
        }

        // Esc, P or the pad's Back button pause (the menu has quit, restart and the move list)
        if (input.Pressed(Keys.Escape) || input.Pressed(Keys.P) || input.Pressed(0, Buttons.Back) || input.Pressed(1, Buttons.Back))
        {
            _pause = new PauseMenu(_assets, _match.P1.Character, _match.P2.Character,
                _story != null ? _story.QuitLabel : "QUIT TO FIGHTER SELECT");
            return;
        }

        if (input.Pressed(Keys.F5))
        {
            Restart();
            return;
        }

        if (input.Pressed(Keys.F1))
            _showDebug = !_showDebug;
        // live rigs (lit by the arena) or the baked sprites - to compare the two
        if (input.Pressed(Keys.F4))
            _assets.FighterRenderer.LiveRigs = !_assets.FighterRenderer.LiveRigs;
        // 3D models or sprites, for fighters that have a model
        if (input.Pressed(Keys.F6))
            _assets.Models.Enabled = !_assets.Models.Enabled;
        if (_dummy != null && input.Pressed(Keys.F2))
            _dummy.Mode = (DummyMode)(((int)_dummy.Mode + 1) % Enum.GetValues<DummyMode>().Length);
        if (_dummy != null && input.Pressed(Keys.F3))
            _match.FullMeters = !_match.FullMeters;

        _tick++;
        var keys = input.Keyboard;
        var p1Input = _p1Cpu?.NextInput(_match.P1, _match.P2)
            ?? PlayerControls.Read(keys, input.Pad(0), KeyboardLayout.PlayerOne);
        var p2Input = _dummy?.NextInput(_match.P2, _match.P1)
            ?? _p2Cpu?.NextInput(_match.P2, _match.P1)
            ?? PlayerControls.Read(keys, input.Pad(1), KeyboardLayout.PlayerTwo);

        _match.Tick(p1Input, p2Input);
        _recorder?.Add(p1Input.Held, p2Input.Held);
        _frames?.Observe(_match);

        foreach (var matchEvent in _match.Events)
            HandleEvent(matchEvent);

        BurnVictim();
        _sparks.Gore = _assets.FighterRenderer.Gore;
        _sparks.Update();
        _reactions.Update();
        _fx.Update(_match, _sparks, _assets.FighterRenderer.Gore);
        if (_shake > 0)
            _shake--;
        if (_calloutTime > 0)
            _calloutTime--;

        if (_match.Phase == MatchPhase.MatchOver && _match.PhaseTime > 60)
            SaveReplay();
        if (_match.Phase == MatchPhase.MatchOver && _match.PhaseTime > 60 && (input.Confirm || _match.PhaseTime > 600))
        {
            if (_story == null)
                _game.ShowCharacterSelect(_setup.Mode);
            else if (!_storyFinished)
            {
                _storyFinished = true;
                _story.Finished(_match);
            }
        }
    }

    // A Live Fire tick: no pausing (the other player's still going), Esc twice to leave, and the fight runs
    // through the rollback session - which might run it several frames at once, or not at all while it
    // waits for the other side
    private void UpdateOnline(InputState input)
    {
        var online = _online!;
        if (_leaveArmed > 0)
            _leaveArmed--;
        if (input.Pressed(Keys.Escape) || input.Pressed(0, Buttons.Back))
        {
            if (_leaveArmed > 0)
            {
                BackToLobby();
                return;
            }
            _leaveArmed = 120;
        }
        if (input.Pressed(Keys.F1))
            _showDebug = !_showDebug;

        if (!online.Link.Connected || !online.Link.PeerPresent || _net!.PeerLeftFight)
        {
            _netProblem = !online.Link.Connected ? "LOST THE CONNECTION"
                : online.Link.PeerPresent && _match.Phase != MatchPhase.MatchOver ? "YOUR OPPONENT QUIT THE FIGHT"
                : online.Link.PeerPresent ? "" : "YOUR OPPONENT LEFT";
            if (++_tick % 180 == 0 || input.Confirm)
                BackToLobby();
            return;
        }

        _tick++;
        var local = PlayerControls.Read(input.Keyboard, input.Pad(0), KeyboardLayout.PlayerOne);
        bool ran = _net.Advance(local.Held);

        // what's now final goes into the replay and out to anyone watching
        for (int f = _recordedUpTo + 1; f <= _net.FinalFrame; f++)
        {
            var (p1, p2) = _net.FinalInputs(f);
            _recorder?.Add(p1, p2);
            _recordedUpTo = f;
        }
        if (_feed != null && online.Watchers != null)
            _feed.Send(_net, online.Watchers);
        if (!ran)
            return; // waiting for them

        foreach (var matchEvent in _match.Events)
            HandleEvent(matchEvent);

        BurnVictim();
        _sparks.Gore = _assets.FighterRenderer.Gore;
        _sparks.Update();
        _reactions.Update();
        _fx.Update(_match, _sparks, _assets.FighterRenderer.Gore);
        if (_shake > 0)
            _shake--;
        if (_calloutTime > 0)
            _calloutTime--;

        if (_match.Phase == MatchPhase.MatchOver && _match.PhaseTime > 60)
            SaveReplay();
        if (_match.Phase == MatchPhase.MatchOver && _match.PhaseTime > 60 && (input.Confirm || _match.PhaseTime > 480))
            BackToLobby();
    }

    private void BackToLobby()
    {
        var online = _online!;
        online.Lobby.FightOver(_net!.LobbyMessages, Winner(), online.LocalPlayer);
        _game.ShowScreen(online.Lobby);
    }

    // 1 or 2 once someone's won the match, 0 before then
    private int Winner() =>
        _match.MatchWinner == null ? 0 : _match.MatchWinner == _match.P1 ? 1 : 2;

    // Watching someone else's online fight: their P1 sends both players' final inputs and this plays them a
    // little behind. Back to the room when they leave the fight, or a few seconds after it's over.
    private void UpdateWatching(InputState input)
    {
        var watch = _watchFight!;
        if (input.Back)
        {
            watch.Lobby.WatchOver(_watching!.LobbyMessages);
            _game.ShowScreen(watch.Lobby);
            return;
        }
        if (input.Pressed(Keys.F1))
            _showDebug = !_showDebug;
        _tick++;

        bool gone = !watch.Feed.PeerPresent || _watching!.FeedLeft;
        if (gone && _match.Phase != MatchPhase.MatchOver)
            _netProblem = watch.Feed.Connected ? "THE FIGHT WAS STOPPED" : "LOST THE CONNECTION";
        if (gone && (_netProblem.Length > 0 || _match.PhaseTime > 120) && (input.Confirm || _tick % 180 == 0 || _match.Phase == MatchPhase.MatchOver))
        {
            watch.Lobby.WatchOver(_watching!.LobbyMessages);
            _game.ShowScreen(watch.Lobby);
            return;
        }

        if (_watching!.Advance() > 0)
            AfterTicks();
        if (_match.Phase == MatchPhase.MatchOver && _match.PhaseTime > 300)
        {
            watch.Lobby.WatchOver(_watching.LobbyMessages);
            _game.ShowScreen(watch.Lobby);
        }
    }

    // A saved replay: the inputs go straight in. Space pauses (Right steps a frame while paused), holding
    // Right plays it four times as fast.
    private void UpdatePlayback(InputState input)
    {
        var playback = _playback!;
        if (input.Back)
        {
            _game.ShowScreen(playback.Back);
            return;
        }
        if (input.Pressed(Keys.F1))
            _showDebug = !_showDebug;
        if (input.Pressed(Keys.Space) || input.Pressed(0, Buttons.Start))
            _playPaused = !_playPaused;

        var frames = _playFrames!;
        if (_playFrame >= frames.Length && input.Confirm)
        {
            _game.ShowScreen(new FightScreen(_game, _setup, _arena, _arenaIndex, replay: playback));
            return;
        }

        bool fast = input.Keyboard.IsKeyDown(Keys.Right) || input.Pad(0).IsButtonDown(Buttons.RightShoulder);
        int steps = _playPaused ? (input.MenuRight ? 1 : 0) : fast ? 4 : 1;
        int ran = 0;
        for (int i = 0; i < steps && _playFrame < frames.Length; i++, ran++)
        {
            var (p1, p2) = frames[_playFrame++];
            _match.Tick(new FighterInput(p1), new FighterInput(p2));
        }
        if (ran > 0)
        {
            _tick++;
            AfterTicks();
        }
    }

    // sounds, sparks and effects for the newest tick, when the fight's being fed from somewhere else
    private void AfterTicks()
    {
        foreach (var matchEvent in _match.Events)
            HandleEvent(matchEvent);
        BurnVictim();
        _sparks.Gore = _assets.FighterRenderer.Gore;
        _sparks.Update();
        _reactions.Update();
        _fx.Update(_match, _sparks, _assets.FighterRenderer.Gore);
        if (_shake > 0)
            _shake--;
        if (_calloutTime > 0)
            _calloutTime--;
    }

    // Saves the finished fight to watch again. Once per fight, and never one that was barely started.
    private void SaveReplay()
    {
        if (_replaySaved || _recorder == null || _recorder.Count < 60)
            return;
        _replaySaved = true;
        var replay = _recorder.Finish(new Replay
        {
            Mode = _online != null ? (_online.Tournament ? "TOURNAMENT" : "LIVE FIRE") : _setup.Mode switch
            {
                GameMode.VsHuman => "VERSUS",
                GameMode.Watch => "WATCH",
                GameMode.Survival => "SURVIVAL",
                _ => "GRUDGE MATCH"
            },
            P1 = _setup.P1.Id,
            P2 = _setup.P2.Id,
            P1Palette = _setup.P1Palette,
            P2Palette = _setup.P2Palette,
            P1Simple = _match.P1.SimpleInputs,
            P2Simple = _match.P2.SimpleInputs,
            P1Name = _online?.P1Name,
            P2Name = _online?.P2Name,
            Arena = _arena.Id,
            Winner = Winner()
        });
        try
        {
            replay.Save(ReplaysScreen.Folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // not being able to save a replay should never get in the way of the game
        }
    }

    // the online readout: a warning if something's wrong, and with F1 the netcode's numbers
    private void DrawNetStatus(SpriteBatch batch)
    {
        var small = _assets.SmallFont;
        var at = new Vector2(CherryForgeGame.CanvasWidth / 2f, 132);
        if (_watching != null)
        {
            if (_netProblem.Length > 0)
                ComicText.Extruded(batch, _assets.BigFont, _netProblem, new Vector2(at.X, 300), Color.White, new Color(110, 6, 12), 0.6f, depth: 5, ink: 3);
            else
                ComicText.Inked(batch, small, _watching.Received == 0 ? "WAITING FOR THE FIGHT..." : "WATCHING", at, ForgeColours.Steel * 0.8f, 0.9f);
            if (_showDebug)
                small.DrawCentred(batch, $"frame {_watching.Frame}   buffered {_watching.Behind}", at + new Vector2(0, 26), ForgeColours.Steel * 0.7f, 0.75f);
            return;
        }
        var net = _net!;
        if (_netProblem.Length > 0)
            ComicText.Extruded(batch, _assets.BigFont, _netProblem, new Vector2(at.X, 300), Color.White, new Color(110, 6, 12), 0.6f, depth: 5, ink: 3);
        else if (net.Desynced)
            ComicText.Inked(batch, small, $"OUT OF SYNC AT FRAME {net.DesyncFrame}", at, new Color(255, 120, 110), 0.9f);
        else if (net.FramesAhead > RollbackSession.MaxPrediction - 2)
            ComicText.Inked(batch, small, "WAITING FOR YOUR OPPONENT", at, ForgeColours.Steel, 0.9f);
        if (_leaveArmed > 0)
            ComicText.Inked(batch, small, "PRESS ESC AGAIN TO LEAVE", at + new Vector2(0, 26), new Color(255, 120, 110), 0.9f);
        if (_showDebug)
            small.DrawCentred(batch, $"frame {net.Frame}   ahead {net.FramesAhead}   rolled back {net.RolledBackFrames}   waited {net.StalledTicks}",
                at + new Vector2(0, 52), ForgeColours.Steel * 0.7f, 0.75f);
    }

    private void DrawPlayback(SpriteBatch batch)
    {
        var small = _assets.SmallFont;
        var frames = _playFrames!;
        var at = new Vector2(CherryForgeGame.CanvasWidth / 2f, 132);
        string state = _playFrame >= frames.Length ? "END OF REPLAY" : _playPaused ? "PAUSED" : "REPLAY";
        int seconds = _playFrame / 60, total = frames.Length / 60;
        ComicText.Inked(batch, small, $"{state}   {seconds / 60}:{seconds % 60:00} / {total / 60}:{total % 60:00}", at, ForgeColours.Steel, 0.9f);
        small.DrawCentred(batch, "Space pause   Right step / hold to speed up   Esc back", at + new Vector2(0, 26), ForgeColours.Steel * 0.6f, 0.75f);
    }

    private void Restart()
    {
        var again = new FightScreen(_game, _setup, _arena, _arenaIndex, _story);
        again.KeepLabSettings(this);
        _game.ShowScreen(again);
    }

    // leaving a story fight leaves the story
    private void Leave()
    {
        if (_story != null)
            _game.ShowMainMenu();
        else
            _game.ShowCharacterSelect(_setup.Mode);
    }

    // F5 in the Combat Lab resets the positions but keeps the dummy and meter settings
    private void KeepLabSettings(FightScreen from)
    {
        if (_dummy == null || from._dummy == null)
            return;
        _dummy.Mode = from._dummy.Mode;
        _match.FullMeters = from._match.FullMeters;
        _showDebug = from._showDebug;
    }

    // the arena's own track (or the shared fight track), then the victory sting once it's over
    public string? Music => _match.Phase == MatchPhase.MatchOver ? "victory"
        : _assets.Music.Has(_arena.Id) ? _arena.Id : "fight";

    public bool MusicLoops => _match.Phase != MatchPhase.MatchOver;

    // where a sound sits left to right, from where it happened relative to the camera
    private float PanAt(float x) => Math.Clamp((x - _match.CameraX.ToFloat()) / 180f, -0.8f, 0.8f);

    // whichever fighter's nearest to where it happened - for sounds that belong to someone (a swing, a jump)
    private Fighter NearestTo(float x) =>
        Math.Abs(_match.P1.X.ToFloat() - x) <= Math.Abs(_match.P2.X.ToFloat() - x) ? _match.P1 : _match.P2;

    private Fighter Victim()
    {
        var (p1, p2) = (_match.P1, _match.P2);
        return p1.State is FighterState.HitStun or FighterState.Fall or FighterState.GuardHit or FighterState.Dazed ? p1 : p2;
    }

    private Fighter Other(Fighter fighter) => fighter == _match.P1 ? _match.P2 : _match.P1;

    // heavies (the z and c normals) and specials get the bigger whoosh
    private static bool HeavySwing(Fighter fighter) =>
        fighter.ActiveState is { Number: var n } && (n >= 1000 || (n is >= 200 and < 700 && n % 100 is 20 or 50));

    // a fighter's own sound if they have one (their voice, their impacts), otherwise the shared one
    private void Play(string name, float volume, float x, Fighter? whose = null, float pitch = 0f) =>
        _assets.Sounds.Play(name, volume, pitch, PanAt(x), whose?.Character.Id);

    // voices: only fighters with their own recordings say anything (content/fighters/<id>/sounds)
    private void Voice(string name, Fighter fighter, float volume = 0.9f)
    {
        if (_assets.Sounds.Has(fighter.Character.Id + "/" + name))
            _assets.Sounds.Play(name, volume, 0f, PanAt(fighter.X.ToFloat()), fighter.Character.Id);
    }

    private Character OwnerOf(Projectile projectile) =>
        (projectile.Owner == 1 ? _match.P1 : _match.P2).Character;

    private void HandleEvent(MatchEvent e)
    {
        _reactions.React(e);
        var music = _assets.Music;
        switch (e.Kind)
        {
            case MatchEventKind.Swing:
                var swinger = NearestTo(e.X);
                Play(HeavySwing(swinger) ? "swing_heavy" : "swing", 0.45f, e.X, swinger);
                break;
            case MatchEventKind.ProjectileFired:
                Play("ki_fire", 0.7f, e.X, NearestTo(e.X));
                break;
            case MatchEventKind.ProjectileClash:
                _sparks.Spawn(e.X, e.Y, SparkKind.Heavy);
                _fx.Clash(e.X, e.Y);
                Play("clash", 0.9f, e.X);
                _shake = Math.Max(_shake, 4);
                break;
            case MatchEventKind.Hit:
                _sparks.Spawn(e.X, e.Y, SparkKind.Light, HitDirection());
                _fx.Hit(heavy: false, HitDirection());
                Play("hit_light", 0.8f, e.X, Other(Victim()));
                break;
            case MatchEventKind.HeavyHit:
                _sparks.Spawn(e.X, e.Y, SparkKind.Heavy, HitDirection());
                _fx.Hit(heavy: true, HitDirection());
                Play("hit_heavy", 0.9f, e.X, Other(Victim()));
                Voice("hurt", Victim());
                _shake = Math.Max(_shake, 6);
                break;
            case MatchEventKind.Guard:
                _sparks.Spawn(e.X, e.Y, SparkKind.Guard);
                Play("block", 0.75f, e.X);
                break;
            case MatchEventKind.KnockOut:
                var down = _match.P1.IsKnockedOut ? _match.P1 : _match.P2;
                _sparks.KnockOutBurst(e.X, e.Y);
                _fx.KnockOut(down);
                Play("ko", 1f, e.X);
                Voice("down", down);
                music.Duck(2.5f, 0.3f);
                _shake = Math.Max(_shake, 14);
                break;
            case MatchEventKind.FloorImpact:
                Play("land", 0.6f, e.X);
                _shake = Math.Max(_shake, 4);
                break;
            case MatchEventKind.Fight:
                _assets.Sounds.Play("fight", 0.7f);
                break;
            case MatchEventKind.RoundCall:
                _sparks.Clear();
                _fx.Reset();
                _assets.Sounds.Play("round", 0.6f);
                break;
            case MatchEventKind.CinematicStart:
                Play("cinematic_start", 1f, e.X);
                music.Duck(4f, 0.25f);
                _shake = Math.Max(_shake, 10);
                Callout(CinematicName());
                break;
            case MatchEventKind.CinematicImpact:
                _sparks.Spawn(e.X, e.Y, SparkKind.Heavy, HitDirection());
                _fx.Hit(heavy: true, HitDirection());
                Play("cinematic_impact", 1f, e.X);
                music.Duck(2f, 0.25f);
                _shake = Math.Max(_shake, 14);
                break;
            case MatchEventKind.KiCharge:
                var charging = NearestTo(e.X);
                Play("ki_charge", 0.6f, e.X, charging);
                Voice("ki", charging);
                break;
            case MatchEventKind.Counter:
                _sparks.Spawn(e.X, e.Y, SparkKind.Heavy);
                Play("counter", 1f, e.X);
                _shake = Math.Max(_shake, 8);
                Callout("COUNTER");
                break;
            case MatchEventKind.StrikeWhileHot:
                _assets.Sounds.Play("meltdown", 0.9f);
                music.Duck(5f, 0.2f);
                break;
            case MatchEventKind.MeltdownFinish:
                Play("cinematic_impact", 1f, e.X);
                Play("ko", 0.8f, e.X, pitch: -0.2f);
                _shake = Math.Max(_shake, 18);
                if (_match.FinishEffect == "shatter" && _assets.FighterRenderer.Gore && _match.MeltdownVictim is { } victim)
                {
                    var (l, t, r, b) = BodyArea(victim);
                    _sparks.Shatter(l, t, r, b);
                }
                break;
            case MatchEventKind.Grab:
                Play("grab", 0.9f, e.X);
                _shake = Math.Max(_shake, 3);
                break;
            case MatchEventKind.ThrowEscape:
                _sparks.Spawn(e.X, e.Y, SparkKind.Guard);
                Play("escape", 1f, e.X);
                Callout("ESCAPE");
                break;
            case MatchEventKind.WallBounce:
                _sparks.Spawn(e.X, e.Y, SparkKind.Heavy);
                Play("wall_bounce", 1f, e.X);
                _shake = Math.Max(_shake, 10);
                break;
            case MatchEventKind.Overheat:
                Play("overheat", 0.8f, e.X);
                Callout("OVERHEAT");
                break;
            case MatchEventKind.Armour:
                _sparks.Spawn(e.X, e.Y, SparkKind.Guard);
                Play("armour", 0.9f, e.X);
                _shake = Math.Max(_shake, 5);
                break;
            case MatchEventKind.SuperPause:
                var super = NearestTo(e.X);
                Play("super", 1f, e.X, super);
                Voice("special", super);
                music.Duck(1.5f, 0.35f);
                _shake = Math.Max(_shake, 6);
                break;
        }
    }

    // which way the last hit was going: from whoever's attacking towards whoever's taking it
    private int HitDirection()
    {
        var (p1, p2) = (_match.P1, _match.P2);
        var victim = p1.State is FighterState.HitStun or FighterState.Fall or FighterState.GuardHit or FighterState.Dazed
            || (_match.Cinematic is { } c && c.Victim == p1) ? p1 : p2;
        var attacker = victim == p1 ? p2 : p1;
        return victim.X >= attacker.X ? 1 : -1;
    }

    // the move's name, shouted as its sequence starts
    private string CinematicName()
    {
        if (_match.Cinematic is not { } c)
            return "HEARTFIRE";
        var special = c.Attacker.Character.SpecialMoves.FirstOrDefault(m => m.StateNumber == c.Move);
        return (special?.CommandName ?? (c.IsMeltdown ? "MELTDOWN" : "HEARTFIRE")).ToUpperInvariant();
    }

    // while a "burn" or "melt" Meltdown plays out, embers keep rising off the victim
    private void BurnVictim()
    {
        if (_match.MeltdownVictim is not { } victim || _match.FinishEffect is not ("burn" or "melt"))
            return;
        if (!_assets.FighterRenderer.Gore || _match.TicksSinceFinish > 100)
            return;

        var (l, t, r, b) = BodyArea(victim);
        _sparks.RiseFrom(l, t, r, b, _match.FinishEffect == "burn" ? 3 : 1);
    }

    // where the fighter's body is, in stage units, from their hurt boxes
    private static (float Left, float Top, float Right, float Bottom) BodyArea(Fighter fighter)
    {
        var boxes = fighter.HurtBoxes().ToList();
        if (boxes.Count == 0)
        {
            float x = fighter.X.ToFloat(), y = fighter.Y.ToFloat();
            return (x - 15, y - 80, x + 15, y);
        }
        return (boxes.Min(b => b.Left.ToFloat()), boxes.Min(b => b.Top.ToFloat()),
                boxes.Max(b => b.Right.ToFloat()), boxes.Max(b => b.Bottom.ToFloat()));
    }

    // How a Meltdown victim is drawn once the killing blow lands - null = don't draw them at all.
    //   shatter - flash-cooled to grey, then gone (the shards are particles)
    //   melt    - glows molten and sinks into the floor
    //   burn    - heats to orange, chars black, fades into the embers
    // With gore off every one of them becomes a quick fade behind a white flash.
    private (Color Tint, float Squash)? VictimLook(Fighter fighter)
    {
        if (fighter != _match.MeltdownVictim || _match.FinishEffect is not { } effect)
            return (Color.White, 1f);

        int t = _match.TicksSinceFinish;
        if (!_assets.FighterRenderer.Gore || effect.Length == 0)
            return effect.Length == 0 ? (Color.White, 1f) : t < 30 ? (Color.White * (1f - t / 30f), 1f) : null;

        switch (effect)
        {
            case "shatter":
                return t < 3 ? (Color.Lerp(Color.White, new Color(160, 175, 195), t / 3f), 1f) : null;

            case "melt":
                if (t > 110)
                    return null;
                float sink = Math.Min(1f, t / 90f);
                var hot = Color.Lerp(Color.White, ForgeColours.Molten, Math.Min(1f, t / 20f));
                return (hot * (t < 90 ? 1f : 1f - (t - 90) / 20f), 1f - 0.9f * sink);

            default: // burn
                if (t > 100)
                    return null;
                var colour = t < 25 ? Color.Lerp(Color.White, ForgeColours.Molten, t / 25f)
                    : Color.Lerp(ForgeColours.Molten, new Color(20, 14, 12), Math.Min(1f, (t - 25) / 35f));
                return (colour * (t < 60 ? 1f : 1f - (t - 60) / 40f), 1f);
        }
    }

    private void Callout(string text)
    {
        _callout = text;
        _calloutTime = 50;
    }

    public void Draw(SpriteBatch batch)
    {
        var device = _game.GraphicsDevice;
        var stage = _arena.Stage;
        // the simulation is fixed-point, drawing is float
        float cameraX = _match.CameraX.ToFloat();
        float cameraY = _match.CameraY.ToFloat();

        // the fight, drawn in stage units into a target sized for the window
        var area = _game.CanvasArea();
        var world = _assets.World;
        world.Fit(area);
        var transform = world.Transform;
        var fighters = _assets.FighterRenderer;
        var models = _assets.Models;
        var arena = _arena.Native;

        // fighters with a rig are posed and lit live first - each into its own target, so before the world's
        fighters.Prepare(batch, _match.P1, _arena.Native, _tick);
        fighters.Prepare(batch, _match.P2, _arena.Native, _tick);

        device.SetRenderTarget(world.Target);
        device.Clear(Color.Black);

        _assets.DrawArena(batch, _arena, 0, cameraX, cameraY, _tick, transform);

        // blood on the floor goes under the fighters' feet, and a cinematic drops the arena into darkness
        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: transform);
        _sparks.DrawStains(batch, _assets.Primitives, stage, cameraX, cameraY);
        _fx.DrawGrit(batch, _assets.Primitives, stage, cameraX, cameraY);
        _fx.DrawBackdrop(batch, _assets.Primitives, stage, cameraX, cameraY, _tick);
        batch.End();

        // a super pause darkens the arena so the fighter who started it stands out
        var superPauseOwner = _match.SuperPauseOwner;
        if (superPauseOwner != null)
        {
            batch.Begin(transformMatrix: transform);
            _assets.Primitives.Rect(batch, 0, 0, WorldView.Width, WorldView.Height, Color.Black * 0.65f);
            batch.End();
        }

        // each fighter gets its own batch: pixel-art ones want sharp pixels, hand-drawn ones smooth
        var (back, front) = DrawOrder();

        // 3D fighters show faintly in a shiny floor, under their shadows (not while a super pause darkens it all)
        if (superPauseOwner == null)
        {
            foreach (var fighter in new[] { back, front })
                if (VictimLook(fighter) != null && models.Draws(fighter))
                    models.DrawReflection(fighter, stage, arena, cameraX, cameraY, _tick);
            models.EndReflections();
        }

        foreach (var fighter in new[] { back, front })
        {
            if (VictimLook(fighter) == null)
                continue;
            if (models.Draws(fighter))
            {
                models.DrawShadow(fighter, stage, arena, cameraX, cameraY, _tick);
                continue;
            }
            batch.Begin(samplerState: FighterRenderer.SamplerFor(fighter), transformMatrix: transform);
            fighters.DrawShadow(batch, fighter, stage, cameraX, cameraY);
            batch.End();
        }

        // afterimages trailing behind anyone moving fast
        batch.Begin(blendState: BlendState.Additive, samplerState: SamplerState.LinearClamp, transformMatrix: transform);
        foreach (var fighter in new[] { back, front })
            if (VictimLook(fighter) != null && !models.Draws(fighter))
                _fx.DrawAfterimages(batch, fighters, fighter, stage, cameraX, cameraY);
        batch.End();
        foreach (var fighter in new[] { back, front })
        {
            if (VictimLook(fighter) is not { } look)
                continue; // burned, melted or shattered away

            if (models.Draws(fighter))
            {
                models.Draw(fighter, stage, arena, cameraX, cameraY, _tick, look.Tint == Color.White ? null : look.Tint, look.Squash);
                continue;
            }
            batch.Begin(samplerState: FighterRenderer.SamplerFor(fighter), transformMatrix: transform);
            fighters.Draw(batch, fighter, stage, cameraX, cameraY, _tick,
                look.Tint == Color.White ? null : look.Tint, look.Squash);
            batch.End();
        }

        // projectiles in front of the fighters, then once more additively so they glow
        if (_match.Projectiles.Count > 0)
        {
            batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: transform);
            foreach (var projectile in _match.Projectiles)
            {
                fighters.DrawProjectile(batch, projectile, OwnerOf(projectile), stage, cameraX, cameraY);
                _fx.DrawEnergy(batch, _assets.Primitives, projectile, stage, cameraX, cameraY, _tick, glow: false);
            }
            batch.End();
            // wrap, so the beams' streaky middles can roll along
            batch.Begin(blendState: BlendState.Additive, samplerState: SamplerState.LinearWrap, transformMatrix: transform);
            foreach (var projectile in _match.Projectiles)
            {
                fighters.DrawProjectile(batch, projectile, OwnerOf(projectile), stage, cameraX, cameraY, glow: true);
                _fx.DrawEnergy(batch, _assets.Primitives, projectile, stage, cameraX, cameraY, _tick, glow: true);
            }
            batch.End();
        }

        // glows on top of the fighters: a pulsing burn while buffed, a bright flash for a super pause
        void Glow(Fighter who, Color colour)
        {
            if (models.Draws(who))
                models.DrawGlow(who, stage, arena, cameraX, cameraY, _tick, colour);
            else
                fighters.DrawGlow(batch, who, stage, cameraX, cameraY, colour);
        }
        batch.Begin(blendState: BlendState.Additive, samplerState: SamplerState.LinearClamp, transformMatrix: transform);
        foreach (var fighter in new[] { back, front })
        {
            if (fighter == superPauseOwner)
                Glow(fighter, ForgeColours.Molten * (0.45f + 0.2f * MathF.Sin(_tick * 0.6f)));
            else if (fighter.IsBuffed)
                Glow(fighter, ForgeColours.Molten * (0.18f + 0.1f * MathF.Sin(_tick * 0.25f)));
            else if (_fx.FiringGlow(fighter, _match.Projectiles, _tick) is { } kiLight)
                Glow(fighter, kiLight);
            else if (fighter.IsCharging)
                Glow(fighter, _fx.KiColour(fighter.Character) * (0.35f + 0.15f * MathF.Sin(_tick * 0.8f)));
            else if (fighter.Overheated)
                Glow(fighter, ForgeColours.Ember * (0.1f + 0.06f * MathF.Sin(_tick * 0.35f)));
        }
        _fx.DrawAuras(batch, _assets.Primitives, _match, stage, cameraX, cameraY, _tick);
        _fx.DrawWorldGlows(batch, _assets.Primitives, stage, cameraX, cameraY);
        batch.End();

        _assets.DrawArena(batch, _arena, 1, cameraX, cameraY, _tick, transform);

        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: transform);
        _reactions.Draw(batch, _assets.Primitives, stage, cameraX, cameraY);
        _sparks.DrawBlood(batch, _assets.Primitives, stage, cameraX, cameraY);
        batch.End();

        batch.Begin(blendState: BlendState.Additive, samplerState: SamplerState.LinearClamp, transformMatrix: transform);
        _reactions.DrawSparks(batch, _assets.Primitives, stage, cameraX, cameraY);
        _sparks.Draw(batch, _assets.Primitives, stage, cameraX, cameraY);
        batch.End();

        // the lights stuttering: the room (and everyone in it) dips dark for a moment
        if (_reactions.Dim > 0f)
        {
            batch.Begin();
            batch.Draw(_assets.Primitives.Pixel, new Rectangle(0, 0, world.Target.Width, world.Target.Height), Color.Black * _reactions.Dim);
            batch.End();
        }

        if (_showDebug)
        {
            batch.Begin(samplerState: SamplerState.PointClamp, transformMatrix: transform);
            fighters.DrawBoxes(batch, _assets.Primitives, _match.P1, stage, cameraX, cameraY);
            fighters.DrawBoxes(batch, _assets.Primitives, _match.P2, stage, cameraX, cameraY);
            foreach (var projectile in _match.Projectiles)
                fighters.DrawProjectileBoxes(batch, _assets.Primitives, projectile, stage, cameraX, cameraY);
            batch.End();
        }

        // the glow round everything bright, worked out from the finished fight before going to the screen
        _assets.Bloom.Prepare(batch, world.Target);

        device.SetRenderTarget(null);
        device.Clear(Color.Black);

        // onto the screen through the camera: leaning in, punching in on hits, tilting, shaking
        var blitSampler = world.SamplerFor(area);
        var sampler = SamplerState.LinearClamp;
        float shake = Math.Min(_shake, 6) * 0.5f;
        batch.Begin(samplerState: sampler);
        _fx.Blit(batch, world.Target, area, transform, stage, cameraX, cameraY, shake, Color.White);
        batch.End();
        _fx.DrawFringe(batch, world.Target, area, transform, stage, cameraX, cameraY, shake, sampler);

        // the grade: harder contrast, darker and a touch redder, with film grain over the top
        _assets.Grade.Draw(batch, world.Target, area, sampler, _tick,
            drawFight: colour => _fx.Blit(batch, world.Target, area, transform, stage, cameraX, cameraY, shake, colour));

        // and the glow added back over it, through the same camera
        if (_assets.Bloom.Glow is { } glow)
        {
            float strength = _assets.Bloom.Strength * (_fx.InCinematic ? 1.25f : 1f);
            batch.Begin(blendState: Bloom.Add, samplerState: SamplerState.LinearClamp);
            _fx.BlitCopy(batch, world.Target, glow, area, transform, stage, cameraX, cameraY, shake,
                new Color(strength, strength, strength, 1f));
            batch.End();
        }
        _fx.DrawScreen(batch, _assets.Primitives, area, _tick);

        batch.Begin(samplerState: blitSampler);

        // gore off: the killing blow is hidden behind a white flash
        if (_match.FinishEffect is { Length: > 0 } && !_assets.FighterRenderer.Gore && _match.TicksSinceFinish < 12)
            batch.Draw(_assets.Primitives.Pixel, area, Color.White * (1f - _match.TicksSinceFinish / 12f));
        batch.End();

        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: _game.CanvasTransform());
        // the HUD steps out of the way while a cinematic plays
        if (!_fx.InCinematic)
            _hud.Draw(batch, _match, _tick, _game.CanvasTransform());
        _fx.DrawCanvas(batch, _assets.Comic, _assets.BigFont, _game.CanvasTransform(), _tick);
        if (_calloutTime > 0)
        {
            // slams in big and settles, then fades
            float fade = Math.Min(1f, _calloutTime / 12f);
            float pop = 1f + Math.Max(0, _calloutTime - 42) * 0.06f;
            var centre = new Vector2(CherryForgeGame.CanvasWidth / 2f, 190);
            ComicText.Extruded(batch, _assets.BigFont, _callout, centre, new Color(245, 236, 220) * fade, new Color(110, 6, 12) * fade,
                0.7f * pop, depth: 6, ink: 3);
        }
        if (_net != null || _watching != null)
            DrawNetStatus(batch);
        if (_playFrames != null)
            DrawPlayback(batch);
        if (_labPanel != null && _dummy != null && _frames != null && !_paused)
            _labPanel.Draw(batch, _match, _dummy.Mode, _showDebug, _frames);
        DrawFooter(batch);
        batch.End();
    }

    // whoever is attacking is drawn on top
    private (Fighter Back, Fighter Front) DrawOrder()
    {
        if (_match.Cinematic is { } c)
            return (c.Victim, c.Attacker);
        return _match.P1.State == FighterState.Attack && _match.P2.State != FighterState.Attack
            ? (_match.P2, _match.P1)
            : (_match.P1, _match.P2);
    }

    private void DrawFooter(SpriteBatch batch)
    {
        var small = _assets.SmallFont;
        float bottom = CherryForgeGame.CanvasHeight - 26;

        if (_pause != null)
        {
            _pause.Draw(batch, _game.CanvasTransform());
            return;
        }

        if (_showDebug)
        {
            small.Draw(batch, DebugLine(_match.P1), new Vector2(40, 620), ForgeColours.Steel * 0.85f, 0.75f);
            small.DrawRightAligned(batch, DebugLine(_match.P2), new Vector2(CherryForgeGame.CanvasWidth - 40, 620), ForgeColours.Steel * 0.85f, 0.75f);
        }

        string keys = _dummy != null
            ? "F1 hitboxes   F2 dummy   F3 full meter   F4 lighting   F5 reset   Esc pause and move list"
            : "F1 hitboxes   F4 lighting   F5 restart   Esc pause and move list";
        small.DrawCentred(batch, keys, new Vector2(CherryForgeGame.CanvasWidth / 2f, bottom),
            ForgeColours.Steel * 0.35f, 0.7f);
    }

    private static string DebugLine(Fighter fighter)
    {
        string move = fighter.ActiveState != null ? $" state {fighter.ActiveState.Number}" : "";
        return $"{fighter.State}{move}  anim {fighter.AnimNumber}  elem {fighter.FrameIndex + 1}  x {fighter.X.ToInt()} y {fighter.Y.ToInt()}";
    }
}
