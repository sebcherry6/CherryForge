using CherryForge.Core.Characters;
using CherryForge.Desktop.Graphics;
using CherryForge.Desktop.Input;
using CherryForge.Desktop.Settings;
using CherryForge.Net;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace CherryForge.Desktop.Screens;

// Live Fire: fighting someone over the internet.
//
//   1. The menu: host a room (public, or private with just a code), join one with a code, pick from the
//      open rooms, or change your name and the network.
//   2. Waiting: the host sees their room code, big, to read out to a friend.
//   3. The lobby: both pick a fighter, the host picks the arena, both lock in, and the fight starts on both
//      machines at once. After the fight it comes back here for a rematch.
//
// The host is always P1. Rooms come from an IRoomService: Epic Online Services normally (online, and
// crossplay whichever store the game came from), or a room server (CherryForge.Server) on your own
// network. The fight itself runs on both machines with rollback (RollbackSession).
public sealed class LiveFireScreen : IScreen
{
    private enum Stage { Menu, Typing, Working, Rooms, Waiting, Lobby }
    private enum Field { Code, Name, Server }
    private enum Item { HostPublic, HostPrivate, JoinCode, OpenRooms, Name, Network, Server, Back }

    private const int Version = 1;

    private static readonly string[] MenuItems =
    {
        "HOST A PUBLIC ROOM", "HOST A PRIVATE ROOM", "JOIN WITH A CODE", "OPEN ROOMS", "YOUR NAME", "NETWORK", "SERVER", "BACK"
    };

    private readonly CherryForgeGame _game;
    private readonly Assets _assets;
    private readonly List<RosterEntry> _fighters;

    private Stage _stage = Stage.Menu;
    private int _selected;
    private long _tick;
    private string _message = "";
    private int _messageTime;

    // typing
    private Field _field;
    private string _typed = "";

    // where rooms come from (Epic Online Services, or a room server), and the job talking to it
    private IRoomService _service;
    private Task? _work;
    private Action? _finish;          // what to do with the job's result, run on the game's thread
    private CancellationTokenSource? _cancel;
    private string _workingOn = "";
    private IReadOnlyList<RoomInfo> _rooms = Array.Empty<RoomInfo>();
    private int _roomPick;

    // the room we're in
    private INetLink? _link;
    private string _code = "";
    private bool _host;

    // the lobby: our pick and theirs
    private int _myFighter;
    private bool _myReady;
    private int _arena;
    private int _lobbyRow;           // 0 = fighter, 1 = arena (host only)
    private string? _theirFighter;
    private bool _theirReady;
    private bool _theirSimple;
    private string _theirName = "";
    private bool _helloSent;
    private bool _fighting;

    public LiveFireScreen(CherryForgeGame game)
    {
        _game = game;
        _assets = game.Assets;
        _fighters = _assets.Roster.Where(r => r.Character != null).ToList();
        _service = PickService();
    }

    // the network the settings ask for; says so if Epic couldn't start and the room server's standing in
    private IRoomService PickService()
    {
        var service = _game.LiveFireRooms(out var problem);
        if (problem != null)
            Say($"{problem} - using the room server");
        return service;
    }

    private string MyName => string.IsNullOrWhiteSpace(_game.Settings.PlayerName) ? "Fighter" : _game.Settings.PlayerName;

    // ---- update -----------------------------------------------------------------------------------

    public void Update(InputState input)
    {
        _tick++;
        if (_messageTime > 0)
            _messageTime--;

        switch (_stage)
        {
            case Stage.Menu: UpdateMenu(input); break;
            case Stage.Typing: UpdateTyping(input); break;
            case Stage.Working: UpdateWorking(input); break;
            case Stage.Rooms: UpdateRooms(input); break;
            case Stage.Waiting: UpdateWaiting(input); break;
            case Stage.Lobby: UpdateLobby(input); break;
        }
    }

    private void Say(string message)
    {
        _message = message;
        _messageTime = 240;
    }

    private void UpdateMenu(InputState input)
    {
        if (input.MenuUp || input.MenuDown)
        {
            _selected = (_selected + (input.MenuDown ? 1 : -1) + MenuItems.Length) % MenuItems.Length;
            _assets.Sounds.Play("swing", 0.25f);
        }
        if (input.Back)
        {
            _game.ShowMainMenu();
            return;
        }
        if (!input.Confirm)
            return;

        _assets.Sounds.Play("hit_heavy", 0.5f);
        switch ((Item)_selected)
        {
            case Item.HostPublic: Host(isPublic: true); break;
            case Item.HostPrivate: Host(isPublic: false); break;
            case Item.JoinCode: StartTyping(Field.Code, ""); break;
            case Item.OpenRooms:
                Run("Finding open rooms", token => _service.ListAsync(token), rooms =>
                {
                    _rooms = rooms;
                    _roomPick = 0;
                    _stage = Stage.Rooms;
                });
                break;
            case Item.Name: StartTyping(Field.Name, _game.Settings.PlayerName); break;
            case Item.Network:
                _game.Settings.LiveFireNetwork = _game.Settings.LiveFireNetwork == LiveFireNetwork.Epic
                    ? LiveFireNetwork.RoomServer
                    : LiveFireNetwork.Epic;
                _game.Settings.Save();
                _service = PickService();
                break;
            case Item.Server: StartTyping(Field.Server, _game.Settings.LiveFireServer); break;
            case Item.Back: _game.ShowMainMenu(); break;
        }
    }

    private void Host(bool isPublic) =>
        Run("Making a room", token => _service.HostAsync(MyName, isPublic, token), room =>
        {
            Enter(room);
            _stage = room.Link.PeerPresent ? Stage.Lobby : Stage.Waiting;
            if (_stage == Stage.Lobby)
                EnterLobby();
        });

    private void Join(string code) =>
        Run($"Joining room {code}", token => _service.JoinAsync(code, MyName, token), room =>
        {
            Enter(room);
            EnterLobby();
        });

    private void Enter(RoomConnection room)
    {
        CloseLink();
        _link = room.Link;
        _code = room.Code;
        _host = room.Host;
    }

    // talks to the network in the background; Working shows a spinner until it's done, then finish runs
    // here on the game's thread
    private void Run<T>(string what, Func<CancellationToken, Task<T>> job, Action<T> finish)
    {
        _cancel?.Cancel();
        _cancel = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var token = _cancel.Token;
        _workingOn = what;
        _stage = Stage.Working;
        var work = Task.Run(() => job(token), token);
        _work = work;
        _finish = () => finish(work.Result);
    }

    private void UpdateWorking(InputState input)
    {
        if (input.Back)
        {
            _cancel?.Cancel();
            CloseLink();
            _stage = Stage.Menu;
            return;
        }
        if (_work is not { IsCompleted: true } work)
            return;
        _work = null;
        var finish = _finish;
        _finish = null;
        if (work.IsFaulted || work.IsCanceled)
        {
            var problem = work.Exception?.GetBaseException();
            Say(problem switch
            {
                RoomException e => e.Message,
                null or OperationCanceledException => _game.Settings.LiveFireNetwork == LiveFireNetwork.Epic
                    ? "Epic didn't answer in time - are you online?"
                    : "That took too long - is the room server running?",
                _ => problem.Message
            });
            _stage = Stage.Menu;
            return;
        }
        finish?.Invoke();
    }

    private void StartTyping(Field field, string start)
    {
        _field = field;
        _typed = start;
        _stage = Stage.Typing;
    }

    private void UpdateTyping(InputState input)
    {
        int limit = _field switch { Field.Code => 4, Field.Name => 16, _ => 80 };
        foreach (char c in input.Typed)
        {
            if (_typed.Length >= limit)
                break;
            if (char.IsControl(c))
                continue; // Enter and Backspace come through here too
            if (_field == Field.Code && !char.IsLetter(c))
                continue;
            _typed += _field == Field.Code ? char.ToUpperInvariant(c) : c;
        }
        if (input.Pressed(Keys.Back) && _typed.Length > 0)
            _typed = _typed[..^1];

        if (input.Pressed(Keys.Escape))
        {
            _stage = Stage.Menu;
            return;
        }
        if (!input.Pressed(Keys.Enter))
            return;

        switch (_field)
        {
            case Field.Code when _typed.Length == 4:
                Join(_typed);
                break;
            case Field.Code:
                Say("Room codes are four letters");
                break;
            case Field.Name:
                _game.Settings.PlayerName = _typed.Trim().Length > 0 ? _typed.Trim() : "Fighter";
                _game.Settings.Save();
                _stage = Stage.Menu;
                break;
            case Field.Server:
                _game.Settings.LiveFireServer = _typed.Trim().Length > 0 ? _typed.Trim() : "http://localhost:5180";
                _game.Settings.Save();
                _service = PickService();
                _stage = Stage.Menu;
                break;
        }
    }

    private void UpdateRooms(InputState input)
    {
        if (input.Back)
        {
            _stage = Stage.Menu;
            return;
        }
        if (_rooms.Count == 0)
            return;
        if (input.MenuUp || input.MenuDown)
            _roomPick = (_roomPick + (input.MenuDown ? 1 : -1) + _rooms.Count) % _rooms.Count;
        if (input.Confirm)
            Join(_rooms[_roomPick].Code);
    }

    private void UpdateWaiting(InputState input)
    {
        if (input.Back || _link is not { Connected: true })
        {
            if (_link is { Connected: false })
                Say(_link.Error ?? "Lost the connection");
            CloseLink();
            _stage = Stage.Menu;
            return;
        }
        if (_link.PeerPresent)
        {
            _assets.Sounds.Play("fight", 0.8f);
            EnterLobby();
        }
    }

    // ---- the lobby ----------------------------------------------------------------------------------

    private void EnterLobby()
    {
        _stage = Stage.Lobby;
        _myReady = false;
        _theirReady = false;
        _helloSent = false;
        _lobbyRow = 0;
        _theirName = _link?.PeerName ?? (_host ? "P2" : "P1");
    }

    // back here after a fight: same room, same opponent, pick again
    // (leftovers: anything they sent from the lobby while we were still fighting)
    public void FightOver(IEnumerable<LobbyMessage> leftovers)
    {
        if (_link is not { Connected: true, PeerPresent: true })
        {
            Say("Your opponent's gone");
            CloseLink();
            _stage = Stage.Menu;
            return;
        }
        _stage = Stage.Lobby;
        _fighting = false;
        _myReady = false;
        _theirReady = false;
        _helloSent = false; // says hello again, which gets their latest pick back
        foreach (var message in leftovers)
            HandleLobby(message);
    }

    private void HandleLobby(LobbyMessage message)
    {
        switch (message.Kind)
        {
            case "hello":
                _theirName = message.Name ?? _theirName;
                if (message.Version != Version)
                    Say($"{_theirName} has a different version of the game - fights may not match up");
                // answer with where we're at, so whoever said hello is up to date
                SendPick();
                if (_host)
                    Send(new LobbyMessage("arena") { Arena = _arena });
                break;
            case "pick":
                _theirFighter = message.Fighter;
                _theirReady = message.Ready;
                _theirSimple = message.Simple;
                break;
            case "arena" when !_host:
                _arena = Math.Clamp(message.Arena, 0, _assets.Arenas.Count - 1);
                break;
            case "start" when !_host:
                StartFight(message);
                break;
        }
    }

    private void Send(LobbyMessage message) => _link?.Send(Packets.Lobby(message));

    private void SendPick() => Send(new LobbyMessage("pick")
    {
        Fighter = _fighters[_myFighter].Character!.Id,
        Ready = _myReady,
        Simple = _game.Settings.P1SimpleInputs
    });

    private void UpdateLobby(InputState input)
    {
        if (_fighting)
            return;
        if (_link is not { Connected: true } link || !link.PeerPresent)
        {
            Say(_link is { Connected: true } ? $"{_theirName} left the room" : _link?.Error ?? "Lost the connection");
            if (_host && _link is { Connected: true })
            {
                // the host keeps the room open for someone else
                _stage = Stage.Waiting;
                return;
            }
            CloseLink();
            _stage = Stage.Menu;
            return;
        }

        if (!_helloSent)
        {
            Send(new LobbyMessage("hello") { Name = MyName, Version = Version });
            SendPick();
            if (_host)
                Send(new LobbyMessage("arena") { Arena = _arena });
            _helloSent = true;
        }

        while (link.TryReceive(out var data))
        {
            if (Packets.ReadLobby(data) is not { } message)
                continue; // leftovers from a fight that's just finished
            HandleLobby(message);
            if (_fighting)
                return; // the fight's started
        }

        if (input.Back)
        {
            Send(new LobbyMessage("leave"));
            CloseLink();
            _stage = Stage.Menu;
            return;
        }

        if (_host && (input.MenuUp || input.MenuDown))
            _lobbyRow = 1 - _lobbyRow;

        if (!_myReady && (input.MenuLeft || input.MenuRight))
        {
            int step = input.MenuRight ? 1 : -1;
            if (_lobbyRow == 0)
            {
                _myFighter = (_myFighter + step + _fighters.Count) % _fighters.Count;
                SendPick();
            }
            else
            {
                _arena = (_arena + step + _assets.Arenas.Count) % _assets.Arenas.Count;
                Send(new LobbyMessage("arena") { Arena = _arena });
            }
            _assets.Sounds.Play("swing", 0.25f);
        }

        if (input.Confirm)
        {
            _myReady = !_myReady;
            _assets.Sounds.Play("hit_heavy", _myReady ? 0.8f : 0.3f);
            SendPick();
        }

        // both locked in: the host says go, and both build the same fight
        if (_host && _myReady && _theirReady && _theirFighter != null)
        {
            var start = new LobbyMessage("start")
            {
                P1 = _fighters[_myFighter].Character!.Id,
                P2 = _theirFighter,
                Arena = _arena,
                P1Simple = _game.Settings.P1SimpleInputs,
                P2Simple = _theirSimple
            };
            Send(start);
            StartFight(start);
        }
    }

    private void StartFight(LobbyMessage start)
    {
        var p1 = _assets.FindCharacter(start.P1 ?? "");
        var p2 = _assets.FindCharacter(start.P2 ?? "");
        if (p1 == null || p2 == null || _link == null)
        {
            Say("One of those fighters isn't in this version of the game");
            _myReady = false;
            SendPick();
            return;
        }
        int arena = Math.Clamp(start.Arena, 0, _assets.Arenas.Count - 1);
        var setup = new MatchSetup(GameMode.VsHuman, p1, p2);
        var online = new OnlineFight(_link, _host ? 1 : 2, this, _host ? MyName : _theirName, _host ? _theirName : MyName,
            start.P1Simple, start.P2Simple);
        _assets.Sounds.Play("fight", 1f);
        _fighting = true;
        _game.ShowScreen(new FightScreen(_game, setup, _assets.Arenas[arena], arena, online: online));
    }

    private void CloseLink()
    {
        (_link as IDisposable)?.Dispose();
        _link = null;
    }

    // ---- drawing ------------------------------------------------------------------------------------

    public void Draw(SpriteBatch batch)
    {
        var device = _game.GraphicsDevice;
        device.SetRenderTarget(null);
        device.Clear(Color.Black);

        var comic = _assets.Comic;
        var small = _assets.SmallFont;
        var big = _assets.BigFont;
        var canvas = _game.CanvasTransform();
        float w = CherryForgeGame.CanvasWidth, h = CherryForgeGame.CanvasHeight;

        comic.Begin(canvas);
        comic.Quad(new(0, 0), new(w, 0), new(w, h), new(0, h), ForgeColours.Obsidian);
        comic.SpeedLines(new Vector2(w / 2, 80), 200, 1100, 56, _tick * 0.001f, ForgeColours.Blood * 0.35f);
        comic.Halftone(0, h - 220, w, 220, 13, 4.5f, 0, ForgeColours.Blood * 0.3f);
        comic.Panel(w / 2 - 260, 30, 520, 66, 14, new Color(30, 10, 12), border: 3, shadow: 7);
        DrawStageShapes(comic, w, h);
        comic.Panel(32, h - 44, w - 64, 26, 6, new Color(14, 8, 10) * 0.95f, border: 2, shadow: 3);
        comic.Flush();

        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: canvas);
        ComicText.Extruded(batch, big, "LIVE FIRE", new Vector2(w / 2, 62), ForgeColours.Steel, new Color(110, 6, 12), 0.62f, depth: 5, ink: 3);
        DrawStageWords(batch, small, big, w, h);
        if (_messageTime > 0)
            ComicText.Inked(batch, small, _message, new Vector2(w / 2, h - 80), new Color(255, 120, 110) * Math.Min(1f, _messageTime / 30f), 0.95f);
        small.DrawCentred(batch, Hint(), new Vector2(w / 2, h - 31), ForgeColours.Steel * 0.6f, 0.75f);
        batch.End();
    }

    private string Hint() => _stage switch
    {
        Stage.Menu => "Up/Down choose   Enter pick   Esc back",
        Stage.Typing => "Type, then Enter   Backspace to fix it   Esc to cancel",
        Stage.Working => "Esc to give up",
        Stage.Rooms => "Up/Down choose   Enter join   Esc back",
        Stage.Waiting => "Esc closes the room",
        _ => _host
            ? "Left/Right change   Up/Down fighter or arena   Enter lock in   Esc leave"
            : "Left/Right change fighter   Enter lock in   Esc leave"
    };

    private void DrawStageShapes(ComicUi comic, float w, float h)
    {
        switch (_stage)
        {
            case Stage.Menu:
                for (int i = 0; i < MenuItems.Length; i++)
                {
                    bool on = i == _selected;
                    float pulse = 0.5f + 0.5f * MathF.Sin(_tick * 0.15f);
                    comic.Panel(w / 2 - 230 + (on ? 12 : 0), 150 + i * 56, 460, 40, 12,
                        on ? Color.Lerp(ForgeColours.Blood, new Color(170, 18, 24), pulse) : new Color(30, 24, 28),
                        border: on ? 3 : 2, shadow: on ? 7 : 4);
                }
                break;
            case Stage.Typing:
                comic.Panel(w / 2 - 300, 260, 600, 90, 14, new Color(30, 10, 12), border: 4, shadow: 9);
                break;
            case Stage.Working:
                comic.Burst(new Vector2(w / 2, 330), 40, 70, 12, _tick * 0.08f, ForgeColours.Blood, border: 4);
                break;
            case Stage.Rooms:
                for (int i = 0; i < Math.Min(_rooms.Count, 8); i++)
                    comic.Panel(w / 2 - 260 + (i == _roomPick ? 12 : 0), 150 + i * 52, 520, 40, 10,
                        i == _roomPick ? ForgeColours.Blood : new Color(30, 24, 28), border: 2, shadow: 5);
                break;
            case Stage.Waiting:
                comic.Burst(new Vector2(w / 2, 330), 150, 230, 14, _tick * 0.004f, new Color(70, 6, 10), border: 5);
                break;
            case Stage.Lobby:
                for (int side = 0; side < 2; side++)
                {
                    var centre = new Vector2(side == 0 ? 300 : w - 300, h - 300);
                    bool ready = side == 0 ? ReadyFor(1) : ReadyFor(2);
                    comic.Burst(centre, 120 + (ready ? 20 : 0), 190 + (ready ? 30 : 0), 13, _tick * 0.002f * (side == 0 ? 1 : -1),
                        side == 0 ? new Color(70, 6, 10) : new Color(14, 26, 54), border: 4);
                }
                comic.Panel(w / 2 - 170, h - 170, 340, 40, 10, _lobbyRow == 1 && _host ? ForgeColours.Blood : new Color(30, 24, 28), border: 2, shadow: 5);
                break;
        }
    }

    // is P1 / P2 locked in (the host is always P1)
    private bool ReadyFor(int player) => (player == 1) == _host ? _myReady : _theirReady;

    private void DrawStageWords(SpriteBatch batch, BitmapFont small, BitmapFont big, float w, float h)
    {
        switch (_stage)
        {
            case Stage.Menu:
                for (int i = 0; i < MenuItems.Length; i++)
                {
                    bool on = i == _selected;
                    bool epic = _game.Settings.LiveFireNetwork == LiveFireNetwork.Epic;
                    string label = (Item)i switch
                    {
                        Item.Name => $"YOUR NAME   {MyName}",
                        Item.Network => $"NETWORK   {_service.Name}",
                        Item.Server => epic ? "ROOM SERVER   (not used with Epic)" : $"ROOM SERVER   {_game.Settings.LiveFireServer}",
                        _ => MenuItems[i]
                    };
                    var at = new Vector2(w / 2 + (on ? 12 : 0), 170 + i * 56);
                    if (on)
                        ComicText.Extruded(batch, small, label, at, new Color(245, 236, 220), new Color(40, 0, 4), 1.05f, depth: 2, ink: 2);
                    else
                        ComicText.Inked(batch, small, label, at, ForgeColours.Steel * 0.85f, 1f, 1.5f);
                }
                break;
            case Stage.Typing:
                string title = _field switch { Field.Code => "ROOM CODE", Field.Name => "YOUR NAME", _ => "SERVER ADDRESS" };
                ComicText.Inked(batch, small, title, new Vector2(w / 2, 230), ForgeColours.Steel, 1.1f);
                bool caret = _tick / 30 % 2 == 0;
                ComicText.Inked(batch, _field == Field.Code ? big : small, _typed + (caret ? "_" : " "),
                    new Vector2(w / 2, 305), Color.White, _field == Field.Code ? 0.8f : 1.2f, 2);
                break;
            case Stage.Working:
                ComicText.Inked(batch, small, _workingOn.ToUpperInvariant() + new string('.', (int)(_tick / 15 % 4)),
                    new Vector2(w / 2, 430), ForgeColours.Steel, 1.1f);
                break;
            case Stage.Rooms:
                if (_rooms.Count == 0)
                    ComicText.Inked(batch, small, "NO OPEN ROOMS RIGHT NOW - HOST ONE", new Vector2(w / 2, 300), ForgeColours.Steel, 1.1f);
                for (int i = 0; i < Math.Min(_rooms.Count, 8); i++)
                {
                    var room = _rooms[i];
                    ComicText.Inked(batch, small, $"{room.Code}   {room.Name ?? "?"}   waiting",
                        new Vector2(w / 2 + (i == _roomPick ? 12 : 0), 170 + i * 52), ForgeColours.Steel, 1f);
                }
                break;
            case Stage.Waiting:
                ComicText.Inked(batch, small, "YOUR ROOM", new Vector2(w / 2, 240), ForgeColours.Steel, 1.1f);
                ComicText.Extruded(batch, big, _code, new Vector2(w / 2, 330), Color.White, new Color(110, 6, 12), 1.4f, depth: 8, ink: 4);
                ComicText.Inked(batch, small, "Give your opponent the code. Waiting for them" + new string('.', (int)(_tick / 15 % 4)),
                    new Vector2(w / 2, 440), ForgeColours.Steel * 0.9f, 1f);
                break;
            case Stage.Lobby:
                DrawLobby(batch, small, big, w, h);
                break;
        }
    }

    private void DrawLobby(SpriteBatch batch, BitmapFont small, BitmapFont big, float w, float h)
    {
        ComicText.Inked(batch, small, $"ROOM {_code}", new Vector2(w / 2, 120), ForgeColours.Steel * 0.8f, 0.9f);
        ComicText.Extruded(batch, big, "VS", new Vector2(w / 2, h / 2 - 20), Color.White, new Color(110, 6, 12), 0.9f, depth: 6, ink: 3);

        string? p1Id = _host ? _fighters[_myFighter].Character!.Id : _theirFighter;
        string? p2Id = _host ? _theirFighter : _fighters[_myFighter].Character!.Id;
        string p1Name = _host ? MyName : _theirName;
        string p2Name = _host ? _theirName : MyName;
        DrawSide(batch, small, big, p1Id, p1Name, ReadyFor(1), new Vector2(300, h - 300), faceLeft: false, mine: _host, palette: 1);
        DrawSide(batch, small, big, p2Id, p2Name, ReadyFor(2), new Vector2(w - 300, h - 300), faceLeft: true, mine: !_host,
            palette: p1Id == p2Id ? 2 : 1);

        var arena = _assets.Arenas[_arena];
        string arenaLabel = $"ARENA   {(_host ? "<  " : "")}{arena.Stage.DisplayName.ToUpperInvariant()}{(_host ? "  >" : "")}";
        ComicText.Inked(batch, small, arenaLabel, new Vector2(w / 2, h - 150), ForgeColours.Steel, 0.95f);
    }

    private void DrawSide(SpriteBatch batch, BitmapFont small, BitmapFont big, string? id, string name, bool ready,
        Vector2 centre, bool faceLeft, bool mine, int palette)
    {
        var character = id == null ? null : _assets.FindCharacter(id);
        if (character != null)
        {
            var feet = centre + new Vector2(0, 150);
            _assets.Portraits.Draw(batch, character, palette, feet, 3.2f, _tick, faceLeft, Color.White);
            ComicText.Inked(batch, small, character.DisplayName.ToUpperInvariant(), centre + new Vector2(0, 175), Color.White, 1.2f);
        }
        else
        {
            ComicText.Inked(batch, small, "PICKING...", centre, ForgeColours.Steel * 0.7f, 1.1f);
        }
        ComicText.Inked(batch, small, name + (mine ? "  (YOU)" : ""), centre + new Vector2(0, -200), ForgeColours.Steel, 1f);
        if (mine && !ready && _lobbyRow == 0)
            ComicText.Inked(batch, small, "<                    >", centre + new Vector2(0, 175), ForgeColours.Molten, 1.2f);
        if (ready)
            ComicText.Extruded(batch, big, "READY", centre + new Vector2(0, -140), new Color(245, 236, 220), new Color(110, 6, 12), 0.5f, depth: 4, ink: 3);
    }
}

// What a fight needs to be played online: the link to the other player, which side we are, and where to go
// back to afterwards.
public sealed record OnlineFight(INetLink Link, int LocalPlayer, LiveFireScreen Lobby, string P1Name, string P2Name,
    bool P1Simple, bool P2Simple);
