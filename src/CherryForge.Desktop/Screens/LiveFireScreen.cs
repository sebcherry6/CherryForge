using CherryForge.Core.Characters;
using CherryForge.Desktop.Graphics;
using CherryForge.Desktop.Input;
using CherryForge.Desktop.Settings;
using CherryForge.Net;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace CherryForge.Desktop.Screens;

// Live Fire: fighting people over the internet.
//
//   1. The menu: Quick Match (find or make a ranked duel), host a duel or a tournament (public, or private
//      with just a code), join one with a code, pick from the open rooms, see the rankings, or change your
//      name and the network.
//   2. A duel room: two players pick fighters, the host picks the arena, both lock in and the fight starts
//      on both machines at once. Afterwards it's back here for a rematch.
//   3. A tournament room: up to eight players. The host picks double or single elimination and starts it;
//      the bracket calls each fight in turn, and everyone not in it watches. The winner's crowned at the end.
//
// The host runs the room: it sends the room's state, decides when fights start and keeps the bracket. Every
// fight is played between its two fighters with rollback (RollbackSession); its P1 sends the settled
// inputs to everyone else, who watch with a SpectatorSession. Rooms come from an IRoomService: Epic Online
// Services normally (crossplay whichever store the game came from), or a room server on your own network.
public sealed class LiveFireScreen : IScreen
{
    private enum Stage { Menu, Typing, Working, Rooms, Room }
    private enum Field { Code, Name, Server }
    private enum Item { QuickMatch, HostDuel, HostTournament, Privacy, JoinCode, OpenRooms, Rankings, Name, Network, Server, Back }
    private enum Phase { Lobby, Running, Finished }

    private const int Version = 2;

    // how long "next up" shows before the host starts the fight
    private const int CallDelay = 180;

    private static readonly string[] MenuItems =
    {
        "QUICK MATCH", "HOST A DUEL", "HOST A TOURNAMENT", "ROOMS ARE", "JOIN WITH A CODE", "OPEN ROOMS", "RANKINGS",
        "YOUR NAME", "NETWORK", "ROOM SERVER", "BACK"
    };

    // waiting alone in a quick-match room, how often to look for someone else waiting
    private const int QuickScanEvery = 300;

    // what each player in the room has told us
    private sealed class Player
    {
        public string Name = "Fighter";
        public string? Fighter;
        public bool Simple;
        public bool Ready;
        public bool InFight;
        public int Rating;
    }

    private readonly CherryForgeGame _game;
    private readonly Assets _assets;
    private readonly List<RosterEntry> _fighters;

    private Stage _stage = Stage.Menu;
    private int _selected;
    private bool _private;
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
    private INetRoom? _room;
    private string _code = "";
    private bool _tournament;
    private bool _ranked;
    private Task<IReadOnlyList<RoomInfo>>? _scan;
    private Task<PlayerRecord?>? _sync;
    private readonly Dictionary<string, Player> _players = new();
    private bool _helloSent;

    // my own pick
    private int _myFighter;
    private int _row;                 // which row the host has highlighted (fighter, arena/format, start)

    // the room's state (the host decides it, everyone else hears it)
    private int _arena;
    private Phase _phase = Phase.Lobby;
    private BracketFormat _format = BracketFormat.DoubleElimination;
    private BracketRecord? _record;
    private Bracket? _bracket;

    // the host's fight-calling
    private int _fightNumber;
    private int _callTimer;
    private int _playing = -1;        // the bracket match being fought right now (host)

    // the fight or watching we're off doing, to make sense of what comes back
    private string? _fightPeer;
    private int _fightMatch = -1;
    private bool _away;
    private int _lastFight;           // the newest fight we've been in or watched; our picks say we're back from it

    public LiveFireScreen(CherryForgeGame game)
    {
        _game = game;
        _assets = game.Assets;
        _fighters = _assets.Roster.Where(r => r.Character != null).ToList();
        _service = PickService();
        SyncRecord();
    }

    // Epic's copy of your record replaces this PC's once it's fetched
    private void SyncRecord()
    {
        if (_service.Rankings is { } rankings)
            _sync = Task.Run(() => rankings.MineAsync(MyName, new CancellationTokenSource(TimeSpan.FromSeconds(20)).Token));
    }

    private void TakeSyncedRecord()
    {
        if (_sync is not { IsCompleted: true } sync)
            return;
        _sync = null;
        if (sync.IsCompletedSuccessfully && sync.Result is { } record)
        {
            var settings = _game.Settings;
            settings.OnlineWins = record.Wins;
            settings.OnlineLosses = record.Losses;
            settings.OnlineRating = record.Rating;
            settings.Save();
        }
    }

    private string MyName => string.IsNullOrWhiteSpace(_game.Settings.PlayerName) ? "Fighter" : _game.Settings.PlayerName;
    private bool IsHost => _room?.IsHost ?? false;
    private string MyFighterId => _fighters[_myFighter].Character!.Id;

    // the network the settings ask for; says so if Epic couldn't start and the room server's standing in
    private IRoomService PickService()
    {
        var service = _game.LiveFireRooms(out var problem);
        if (problem != null)
            Say($"{problem} - using the room server");
        return service;
    }

    private void Say(string message)
    {
        _message = message;
        _messageTime = 240;
    }

    // ---- update -----------------------------------------------------------------------------------

    public void Update(InputState input)
    {
        _tick++;
        if (_messageTime > 0)
            _messageTime--;
        TakeSyncedRecord();

        switch (_stage)
        {
            case Stage.Menu: UpdateMenu(input); break;
            case Stage.Typing: UpdateTyping(input); break;
            case Stage.Working: UpdateWorking(input); break;
            case Stage.Rooms: UpdateRooms(input); break;
            case Stage.Room: UpdateRoom(input); break;
        }
    }

    private void UpdateMenu(InputState input)
    {
        if (input.MenuUp || input.MenuDown)
        {
            _selected = (_selected + (input.MenuDown ? 1 : -1) + MenuItems.Length) % MenuItems.Length;
            _assets.Sounds.Play("ui_move", 0.45f);
        }
        if (input.Back)
        {
            _game.ShowMainMenu();
            return;
        }
        if ((Item)_selected == Item.Privacy && (input.MenuLeft || input.MenuRight))
            _private = !_private;
        if (!input.Confirm)
            return;

        _assets.Sounds.Play("hit_heavy", 0.5f);
        switch ((Item)_selected)
        {
            case Item.QuickMatch:
                Run("Looking for an opponent", token => QuickMatch.FindAsync(_service, MyName, token), Enter);
                break;
            case Item.Rankings:
                _game.ShowScreen(new RankingsScreen(_game, _service, this));
                break;
            case Item.HostDuel: Host(RoomOptions.Duel(!_private)); break;
            case Item.HostTournament: Host(RoomOptions.Bracket(!_private)); break;
            case Item.Privacy: _private = !_private; break;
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
                SyncRecord();
                break;
            case Item.Server: StartTyping(Field.Server, _game.Settings.LiveFireServer); break;
            case Item.Back: _game.ShowMainMenu(); break;
        }
    }

    private void Host(RoomOptions options) =>
        Run(options.Tournament ? "Making a tournament room" : "Making a room", token => _service.HostAsync(MyName, options, token), Enter);

    private void Join(string code) =>
        Run($"Joining room {code}", token => _service.JoinAsync(code, MyName, token), Enter);

    private void Enter(RoomConnection connection)
    {
        CloseRoom();
        _room = connection.Room;
        _code = connection.Code;
        _tournament = connection.Options.Tournament;
        _ranked = connection.Options.Ranked && !_tournament;
        _scan = null;
        _stage = Stage.Room;
        _players.Clear();
        _players[_room.MyId] = new Player { Name = MyName };
        _helloSent = false;
        _phase = Phase.Lobby;
        _record = null;
        _bracket = null;
        _playing = -1;
        _callTimer = 0;
        _row = 0;
        _away = false;
        _assets.Sounds.Play("fight", 0.6f);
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

    // ---- the room -----------------------------------------------------------------------------------

    private void UpdateRoom(InputState input)
    {
        var room = _room!;
        if (!room.Connected)
        {
            Say(room.Error ?? "Lost the connection");
            CloseRoom();
            _stage = Stage.Menu;
            return;
        }

        if (!_helloSent)
        {
            room.Broadcast(Packets.Lobby(new LobbyMessage("hello") { Name = MyName, Version = Version }));
            SendPick();
            if (IsHost)
                SendRoom();
            _helloSent = true;
        }

        if (SyncMembers())
            return;
        foreach (var member in room.Members)
        {
            while (room.TryReceive(member.Id, out var data))
            {
                if (Packets.ReadLobby(data) is { } message)
                    HandleLobby(member.Id, message);
                if (_away)
                    return; // a fight's started
            }
        }

        if (input.Back)
        {
            room.Broadcast(Packets.Lobby(new LobbyMessage("leave")));
            CloseRoom();
            _stage = Stage.Menu;
            return;
        }

        if (_tournament)
            UpdateTournamentControls(input);
        else
            UpdateDuelControls(input);
        if (_ranked && IsHost && room.Members.Count == 0)
            LookForSomeoneElseWaiting();

        if (IsHost)
            RunTheRoom();
    }

    // Two players can each make a quick-match room at the same moment and both sit waiting. Every few
    // seconds the one with the later code checks for that and moves to the other's room.
    private void LookForSomeoneElseWaiting()
    {
        if (_scan == null)
        {
            if (_tick % QuickScanEvery == 0)
                _scan = Task.Run(() => _service.ListAsync(new CancellationTokenSource(TimeSpan.FromSeconds(10)).Token));
            return;
        }
        if (!_scan.IsCompleted)
            return;
        var scan = _scan;
        _scan = null;
        if (scan.IsCompletedSuccessfully && QuickMatch.ShouldMove(scan.Result, _code) is { } other)
        {
            CloseRoom();
            Join(other.Code);
        }
    }

    // keeps the player list in step with who's actually in the room. True if the room's gone.
    private bool SyncMembers()
    {
        var room = _room!;
        var here = room.Members.Select(m => m.Id).Append(room.MyId).ToHashSet();
        foreach (var gone in _players.Keys.Where(id => !here.Contains(id)).ToList())
        {
            Say($"{_players[gone].Name} left the room");
            _players.Remove(gone);
            if (IsHost && _bracket != null && _record != null && _phase == Phase.Running)
            {
                _record.Forfeited(_bracket, gone);
                if (_playing >= 0 && _bracket.Find(_playing) is { Done: true })
                    _playing = -1;
                AfterBracketChange();
            }
        }
        foreach (var member in room.Members.Where(m => !_players.ContainsKey(m.Id)))
            _players[member.Id] = new Player { Name = member.Name ?? "Fighter" };

        if (!room.Has(room.HostId) && !IsHost)
        {
            Say("The host closed the room");
            CloseRoom();
            _stage = Stage.Menu;
            return true;
        }
        return false;
    }

    private void HandleLobby(string from, LobbyMessage message)
    {
        if (!_players.TryGetValue(from, out var player))
            _players[from] = player = new Player();
        bool fromHost = from == _room!.HostId;

        switch (message.Kind)
        {
            case "hello":
                player.Name = message.Name ?? player.Name;
                if (message.Version != Version)
                    Say($"{player.Name} has a different version of the game - fights may not match up");
                // answer them with where we're at
                _room.Send(from, Packets.Lobby(PickMessage()));
                if (IsHost)
                    _room.Send(from, Packets.Lobby(RoomMessage()));
                break;
            case "pick":
                player.Name = message.Name ?? player.Name;
                player.Fighter = message.Fighter;
                player.Ready = message.Ready;
                player.Simple = message.Simple;
                player.InFight = message.InFight;
                player.Rating = message.Rating;
                break;
            case "room" when fromHost:
                _tournament = message.Tournament;
                _arena = Math.Clamp(message.Arena, 0, _assets.Arenas.Count - 1);
                _format = (BracketFormat)message.Format;
                _phase = (Phase)message.Phase;
                if (message.Players is { Count: >= 2 } seeds)
                {
                    _record = new BracketRecord { Format = _format, Players = seeds, Steps = BracketRecord.ReadSteps(message.Steps) };
                    _bracket = _record.Build();
                }
                else
                {
                    _record = null;
                    _bracket = null;
                }
                break;
            case "start" when fromHost:
                StartFight(message);
                break;
            case "result" when IsHost:
                Result(message.Match, message.Winner);
                break;
        }
    }

    private LobbyMessage PickMessage() => new("pick")
    {
        Name = MyName,
        Fighter = MyFighterId,
        Ready = _players.TryGetValue(_room!.MyId, out var me) && me.Ready,
        Simple = _game.Settings.P1SimpleInputs,
        InFight = _away,
        Fight = _lastFight,
        Rating = _game.Settings.OnlineRating
    };

    private void SendPick() => _room?.Broadcast(Packets.Lobby(PickMessage()));

    private LobbyMessage RoomMessage() => new("room")
    {
        Tournament = _tournament,
        Arena = _arena,
        Format = (int)_format,
        Phase = (int)_phase,
        Players = _record?.Players,
        Steps = _record?.StepsText
    };

    private void SendRoom() => _room?.Broadcast(Packets.Lobby(RoomMessage()));

    private Player Me => _players[_room!.MyId];

    private void ChangeFighter(int step)
    {
        _myFighter = (_myFighter + step + _fighters.Count) % _fighters.Count;
        _assets.Sounds.Play("ui_move", 0.45f);
        SendPick();
    }

    private void UpdateDuelControls(InputState input)
    {
        if (IsHost && (input.MenuUp || input.MenuDown))
            _row = 1 - _row;
        if (!Me.Ready && (input.MenuLeft || input.MenuRight))
        {
            int step = input.MenuRight ? 1 : -1;
            if (_row == 0 || !IsHost)
                ChangeFighter(step);
            else
            {
                _arena = (_arena + step + _assets.Arenas.Count) % _assets.Arenas.Count;
                SendRoom();
            }
        }
        if (input.Confirm && _room!.Members.Count > 0)
        {
            Me.Ready = !Me.Ready;
            _assets.Sounds.Play("hit_heavy", Me.Ready ? 0.8f : 0.3f);
            SendPick();
        }
    }

    // rows for the host before the tournament starts: 0 fighter, 1 format, 2 start
    private void UpdateTournamentControls(InputState input)
    {
        int rows = IsHost && _phase != Phase.Running ? 3 : 1;
        if (input.MenuUp || input.MenuDown)
            _row = (_row + (input.MenuDown ? 1 : -1) + rows) % rows;
        _row = Math.Min(_row, rows - 1);

        if (input.MenuLeft || input.MenuRight)
        {
            if (_row == 0)
                ChangeFighter(input.MenuRight ? 1 : -1);
            else if (_row == 1)
            {
                _format = _format == BracketFormat.DoubleElimination ? BracketFormat.SingleElimination : BracketFormat.DoubleElimination;
                SendRoom();
            }
        }
        if (input.Confirm && IsHost && _row == 2)
        {
            if (_phase == Phase.Finished)
            {
                _phase = Phase.Lobby;
                _record = null;
                _bracket = null;
                SendRoom();
            }
            else
                StartTournament();
        }
        if (input.Confirm && IsHost && _row == 1)
        {
            _format = _format == BracketFormat.DoubleElimination ? BracketFormat.SingleElimination : BracketFormat.DoubleElimination;
            SendRoom();
        }
    }

    private void StartTournament()
    {
        var everyone = _players.Keys.ToList();
        if (everyone.Count < 2)
        {
            Say("A tournament needs at least two players");
            return;
        }
        // shuffled seeding, so joining first isn't an advantage
        var seeds = everyone.OrderBy(_ => Random.Shared.Next()).ToList();
        _record = new BracketRecord { Format = _format, Players = seeds };
        _bracket = _record.Build();
        _phase = Phase.Running;
        _playing = -1;
        _callTimer = 0;
        _assets.Sounds.Play("fight", 1f);
        AfterBracketChange();
    }

    // ---- the host running the room ------------------------------------------------------------------

    private void RunTheRoom()
    {
        if (!_tournament)
        {
            // a duel: both locked in starts it
            var other = _room!.Members.FirstOrDefault();
            if (other != null && Me.Ready && _players.TryGetValue(other.Id, out var them) && them.Ready && them.Fighter != null)
            {
                Me.Ready = false;
                them.Ready = false;
                Broadcast(StartMessage(_room.MyId, other.Id, tournament: false, match: 0, _arena));
            }
            return;
        }

        if (_phase != Phase.Running || _bracket == null || _playing >= 0)
            return;
        var next = _bracket.Next();
        if (next == null)
            return;
        // both fighters back in the room and the "next up" shown for a moment
        bool ready = _players.TryGetValue(next.P1!, out var p1) && !p1.InFight
                     && _players.TryGetValue(next.P2!, out var p2) && !p2.InFight;
        if (!ready)
        {
            _callTimer = 0;
            return;
        }
        if (++_callTimer < CallDelay)
            return;
        _callTimer = 0;
        _playing = next.Id;
        int arena = Random.Shared.Next(_assets.Arenas.Count);
        Broadcast(StartMessage(next.P1!, next.P2!, tournament: true, next.Id, arena));
    }

    private LobbyMessage StartMessage(string p1, string p2, bool tournament, int match, int arena)
    {
        var one = _players[p1];
        var two = _players[p2];
        return new LobbyMessage("start")
        {
            Fight = ++_fightNumber + (Environment.TickCount & 0xFFFF) * 1000,
            Tournament = tournament,
            Match = match,
            P1Id = p1,
            P2Id = p2,
            P1 = one.Fighter ?? MyFighterId,
            P2 = two.Fighter ?? MyFighterId,
            P1Name = one.Name,
            P2Name = two.Name,
            P1Simple = one.Simple,
            P2Simple = two.Simple,
            Arena = arena
        };
    }

    // to everyone, the host included
    private void Broadcast(LobbyMessage message)
    {
        _room!.Broadcast(Packets.Lobby(message));
        HandleLobby(_room.MyId, message);
    }

    // a fight's result reaching the host
    private void Result(int match, string? winner)
    {
        if (_bracket == null || _record == null || winner == null)
            return;
        if (_record.Won(_bracket, match, winner))
        {
            if (_playing == match)
                _playing = -1;
            AfterBracketChange();
        }
        else if (_playing == match && _bracket.Find(match) is { Done: true })
            _playing = -1;
    }

    private void AfterBracketChange()
    {
        if (_bracket?.Finished == true && _phase == Phase.Running)
        {
            _phase = Phase.Finished;
            _row = 2;
            _assets.Sounds.Play("ko", 1f);
        }
        SendRoom();
    }

    // ---- going off to fight or watch, and coming back -----------------------------------------------

    private void StartFight(LobbyMessage start)
    {
        var room = _room!;
        var p1 = _assets.FindCharacter(start.P1 ?? "");
        var p2 = _assets.FindCharacter(start.P2 ?? "");
        if (p1 == null || p2 == null || start.P1Id == null || start.P2Id == null)
        {
            Say("One of those fighters isn't in this version of the game");
            return;
        }
        int arena = Math.Clamp(start.Arena, 0, _assets.Arenas.Count - 1);
        var setup = new MatchSetup(GameMode.VsHuman, p1, p2);
        string p1Name = start.P1Name ?? "P1", p2Name = start.P2Name ?? "P2";
        _fightMatch = start.Tournament ? start.Match : -1;
        if (_players.TryGetValue(start.P1Id, out var one))
            one.InFight = true;
        if (_players.TryGetValue(start.P2Id, out var two))
            two.InFight = true;

        bool fighting = room.MyId == start.P1Id || room.MyId == start.P2Id;
        _lastFight = start.Fight;
        if (!fighting && (_tournament ? _phase != Phase.Running : true))
            return; // a duel's two players only - nothing to watch
        _away = true;
        Me.InFight = true;
        Me.Ready = false;
        _assets.Sounds.Play("fight", 1f);

        if (fighting)
        {
            bool amP1 = room.MyId == start.P1Id;
            _fightPeer = amP1 ? start.P2Id : start.P1Id;
            var opponent = _fightPeer;
            // P1 sends the fight out to everyone else in the room
            Action<byte[]>? watchers = amP1
                ? data =>
                {
                    foreach (var member in room.Members)
                        if (member.Id != opponent)
                            room.Send(member.Id, data);
                }
                : null;
            var online = new OnlineFight(new PeerLink(room, _fightPeer), amP1 ? 1 : 2, this, p1Name, p2Name,
                start.P1Simple, start.P2Simple, start.Tournament, start.Fight, watchers);
            _game.ShowScreen(new FightScreen(_game, setup, _assets.Arenas[arena], arena, online: online));
        }
        else
        {
            // so the host waits for us if we're up next (fighters stay quiet - it'd reach the other one mid-fight)
            SendPick();
            _fightPeer = start.P1Id;
            var watch = new WatchFight(new PeerLink(room, start.P1Id), start.Fight, this, p1Name, p2Name, start.P1Simple, start.P2Simple);
            _game.ShowScreen(new FightScreen(_game, setup, _assets.Arenas[arena], arena, watch: watch));
        }
    }

    // back here after fighting. winner: 1 or 2 if the fight finished, 0 if someone left it.
    // leftovers: anything the opponent sent from the room while we were still fighting.
    public void FightOver(IEnumerable<LobbyMessage> leftovers, int winner, int localPlayer)
    {
        var lefts = leftovers.ToList();
        var opponent = _fightPeer;
        bool opponentHere = opponent != null && _room?.Has(opponent) == true;
        bool theyLeft = lefts.Any(m => m.Kind == "leave" || m.Fight == _lastFight);

        if (_fightMatch >= 0 && opponent != null && _room != null)
        {
            // who won: the fight's winner; whoever quits it loses; and if they've left the room, it's ours
            string? result = winner switch
            {
                0 when !opponentHere => _room.MyId,
                0 when !theyLeft => opponent,          // we left it
                0 => null,                             // they left it - they'll say so
                _ => winner == localPlayer ? _room.MyId : opponent
            };
            if (result != null)
            {
                var message = new LobbyMessage("result") { Match = _fightMatch, Winner = result, Fight = _lastFight };
                if (IsHost)
                    Result(_fightMatch, result);
                else
                    _room.Send(_room.HostId, Packets.Lobby(message));
            }
        }
        // your record: every online fight counts, and ranked duels move your rating
        bool? won = winner switch
        {
            0 when !opponentHere => true,
            0 when !theyLeft => false,
            0 => true,
            _ => winner == localPlayer
        };
        if (opponent != null && won is { } iWon)
            RecordFight(iWon, opponent);

        Back(opponent, lefts);
    }

    private void RecordFight(bool won, string opponent)
    {
        var settings = _game.Settings;
        if (won)
            settings.OnlineWins++;
        else
            settings.OnlineLosses++;
        int? rating = null;
        if (_ranked)
        {
            int theirs = _players.TryGetValue(opponent, out var them) && them.Rating > 0 ? them.Rating : Net.Rating.Start;
            int before = settings.OnlineRating;
            settings.OnlineRating = Net.Rating.After(before, theirs, won);
            rating = settings.OnlineRating;
            int change = settings.OnlineRating - before;
            Say($"RATING {settings.OnlineRating}  ({(change >= 0 ? "+" : "")}{change})");
        }
        settings.Save();
        _service.Rankings?.Record(won, rating);
    }

    // back here after watching
    public void WatchOver(IEnumerable<LobbyMessage> leftovers) => Back(_fightPeer, leftovers.ToList());

    private void Back(string? from, List<LobbyMessage> leftovers)
    {
        _away = false;
        _fightMatch = -1;
        if (_room is not { Connected: true })
        {
            Say(_room?.Error ?? "Lost the connection");
            CloseRoom();
            _stage = Stage.Menu;
            return;
        }
        Me.InFight = false;
        Me.Ready = false;
        _stage = Stage.Room;
        if (from != null)
            foreach (var message in leftovers)
                HandleLobby(from, message);
        SendPick();
        _fightPeer = null;
    }

    private void CloseRoom()
    {
        _room?.Dispose();
        _room = null;
        _players.Clear();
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
        DrawShapes(comic, w, h);
        comic.Panel(32, h - 44, w - 64, 26, 6, new Color(14, 8, 10) * 0.95f, border: 2, shadow: 3);
        comic.Flush();

        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: canvas);
        string title = _stage != Stage.Room ? "LIVE FIRE" : _tournament ? "TOURNAMENT" : _ranked ? "RANKED DUEL" : "DUEL";
        ComicText.Extruded(batch, big, title, new Vector2(w / 2, 62), ForgeColours.Steel, new Color(110, 6, 12), 0.62f, depth: 5, ink: 3);
        DrawWords(batch, small, big, w, h);
        if (_messageTime > 0)
            ComicText.Inked(batch, small, _message, new Vector2(w / 2, h - 80), new Color(255, 120, 110) * Math.Min(1f, _messageTime / 30f), 0.95f);
        small.DrawCentred(batch, Hint(), new Vector2(w / 2, h - 31), ForgeColours.Steel * 0.6f, 0.75f);
        batch.End();
    }

    private string Hint() => _stage switch
    {
        Stage.Menu => "Up/Down choose   Enter pick   Left/Right public or private   Esc back",
        Stage.Typing => "Type, then Enter   Backspace to fix it   Esc to cancel",
        Stage.Working => "Esc to give up",
        Stage.Rooms => "Up/Down choose   Enter join   Esc back",
        _ when _tournament && IsHost => "Left/Right change   Up/Down fighter, format or start   Enter choose   Esc close the room",
        _ when _tournament => "Left/Right change your fighter   Esc leave",
        _ when IsHost => "Left/Right change   Up/Down fighter or arena   Enter lock in   Esc close the room",
        _ => "Left/Right change fighter   Enter lock in   Esc leave"
    };

    private void DrawShapes(ComicUi comic, float w, float h)
    {
        float pulse = 0.5f + 0.5f * MathF.Sin(_tick * 0.15f);
        var lit = Color.Lerp(ForgeColours.Blood, new Color(170, 18, 24), pulse);
        switch (_stage)
        {
            case Stage.Menu:
                for (int i = 0; i < MenuItems.Length; i++)
                {
                    bool on = i == _selected;
                    comic.Panel(w / 2 - 250 + (on ? 12 : 0), 116 + i * 46, 500, 34, 12, on ? lit : new Color(30, 24, 28),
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
                for (int i = 0; i < Math.Min(_rooms.Count, 9); i++)
                    comic.Panel(w / 2 - 300 + (i == _roomPick ? 12 : 0), 130 + i * 52, 600, 40, 10,
                        i == _roomPick ? ForgeColours.Blood : new Color(30, 24, 28), border: 2, shadow: 5);
                break;
            case Stage.Room when !_tournament:
                for (int side = 0; side < 2; side++)
                {
                    var centre = new Vector2(side == 0 ? 300 : w - 300, h - 300);
                    bool ready = DuelSide(side + 1) is { } id && _players.TryGetValue(id, out var p) && p.Ready;
                    comic.Burst(centre, 120 + (ready ? 20 : 0), 190 + (ready ? 30 : 0), 13, _tick * 0.002f * (side == 0 ? 1 : -1),
                        side == 0 ? new Color(70, 6, 10) : new Color(14, 26, 54), border: 4);
                }
                if (IsHost)
                    comic.Panel(w / 2 - 190, h - 170, 380, 40, 10, _row == 1 ? lit : new Color(30, 24, 28), border: 2, shadow: 5);
                break;
            case Stage.Room:
                // players down the left, the bracket (or your fighter) on the right
                comic.Panel(40, 120, 400, 40 + 44 * Math.Max(1, _players.Count), 10, new Color(22, 16, 20), border: 2, shadow: 5);
                comic.Panel(470, 120, w - 510, h - 260, 10, new Color(22, 16, 20), border: 2, shadow: 5);
                if (IsHost && _phase != Phase.Running)
                {
                    comic.Panel(60, h - 230, 360, 38, 10, _row == 1 ? lit : new Color(30, 24, 28), border: 2, shadow: 4);
                    comic.Panel(60, h - 182, 360, 38, 10, _row == 2 ? lit : new Color(30, 24, 28), border: 2, shadow: 4);
                }
                break;
        }
    }

    // the duel's P1 is the host, P2 whoever else is in
    private string? DuelSide(int side)
    {
        if (_room == null)
            return null;
        return side == 1 ? _room.HostId : _room.IsHost ? _room.Members.FirstOrDefault()?.Id : _room.MyId;
    }

    private void DrawWords(SpriteBatch batch, BitmapFont small, BitmapFont big, float w, float h)
    {
        switch (_stage)
        {
            case Stage.Menu:
                bool epic = _game.Settings.LiveFireNetwork == LiveFireNetwork.Epic;
                for (int i = 0; i < MenuItems.Length; i++)
                {
                    bool on = i == _selected;
                    string label = (Item)i switch
                    {
                        Item.QuickMatch => $"QUICK MATCH   (RANKED - YOU'RE {_game.Settings.OnlineRating})",
                        Item.Privacy => _private ? "ROOMS ARE   PRIVATE (CODE ONLY)" : "ROOMS ARE   PUBLIC",
                        Item.Name => $"YOUR NAME   {MyName}",
                        Item.Network => $"NETWORK   {_service.Name}",
                        Item.Server => epic ? "ROOM SERVER   (not used with Epic)" : $"ROOM SERVER   {_game.Settings.LiveFireServer}",
                        _ => MenuItems[i]
                    };
                    var at = new Vector2(w / 2 + (on ? 12 : 0), 133 + i * 46);
                    if (on)
                        ComicText.Extruded(batch, small, label, at, new Color(245, 236, 220), new Color(40, 0, 4), 1.05f, depth: 2, ink: 2);
                    else
                        ComicText.Inked(batch, small, label, at, ForgeColours.Steel * 0.85f, 1f, 1.5f);
                }
                break;
            case Stage.Typing:
                string title = _field switch { Field.Code => "ROOM CODE", Field.Name => "YOUR NAME", _ => "ROOM SERVER ADDRESS" };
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
                for (int i = 0; i < Math.Min(_rooms.Count, 9); i++)
                {
                    var room = _rooms[i];
                    string kind = room.Tournament ? "TOURNAMENT" : room.Ranked ? "RANKED DUEL" : "DUEL";
                    ComicText.Inked(batch, small, $"{room.Code}   {room.Name ?? "?"}   {kind}   {room.Players}/{room.MaxPlayers}",
                        new Vector2(w / 2 + (i == _roomPick ? 12 : 0), 150 + i * 52), ForgeColours.Steel, 1f);
                }
                break;
            case Stage.Room when !_tournament:
                DrawDuel(batch, small, big, w, h);
                break;
            case Stage.Room:
                DrawTournament(batch, small, big, w, h);
                break;
        }
    }

    private void DrawDuel(SpriteBatch batch, BitmapFont small, BitmapFont big, float w, float h)
    {
        ComicText.Inked(batch, small, $"ROOM {_code}", new Vector2(w / 2, 120), ForgeColours.Steel * 0.8f, 0.9f);
        var p1 = DuelSide(1);
        var p2 = DuelSide(2);
        if (p2 == null)
        {
            ComicText.Extruded(batch, big, _code, new Vector2(w / 2, 330), Color.White, new Color(110, 6, 12), 1.4f, depth: 8, ink: 4);
            string waiting = _ranked
                ? "Waiting for an opponent"
                : (_private ? "Give your opponent the code" : "Give your opponent the code, or they'll find it in Open rooms") + ". Waiting for them";
            ComicText.Inked(batch, small, waiting + new string('.', (int)(_tick / 15 % 4)), new Vector2(w / 2, 440), ForgeColours.Steel * 0.9f, 1f);
            return;
        }
        ComicText.Extruded(batch, big, "VS", new Vector2(w / 2, h / 2 - 20), Color.White, new Color(110, 6, 12), 0.9f, depth: 6, ink: 3);
        var one = p1 != null && _players.TryGetValue(p1, out var a) ? a : null;
        var two = _players.TryGetValue(p2, out var b) ? b : null;
        DrawSide(batch, small, big, one, new Vector2(300, h - 300), faceLeft: false, mine: p1 == _room!.MyId, palette: 1);
        DrawSide(batch, small, big, two, new Vector2(w - 300, h - 300), faceLeft: true, mine: p2 == _room.MyId,
            palette: one?.Fighter == two?.Fighter ? 2 : 1);

        var arena = _assets.Arenas[_arena];
        string arenaLabel = $"ARENA   {(IsHost ? "<  " : "")}{arena.Stage.DisplayName.ToUpperInvariant()}{(IsHost ? "  >" : "")}";
        ComicText.Inked(batch, small, arenaLabel, new Vector2(w / 2, h - 150), ForgeColours.Steel, 0.95f);
    }

    private void DrawSide(SpriteBatch batch, BitmapFont small, BitmapFont big, Player? player, Vector2 centre, bool faceLeft, bool mine, int palette)
    {
        var character = player?.Fighter == null ? null : _assets.FindCharacter(player.Fighter);
        if (character != null)
        {
            var feet = centre + new Vector2(0, 150);
            _assets.Portraits.Draw(batch, character, palette, feet, 3.2f, _tick, faceLeft, Color.White);
            ComicText.Inked(batch, small, character.DisplayName.ToUpperInvariant(), centre + new Vector2(0, 175), Color.White, 1.2f);
        }
        else
            ComicText.Inked(batch, small, "PICKING...", centre, ForgeColours.Steel * 0.7f, 1.1f);
        ComicText.Inked(batch, small, (player?.Name ?? "?") + (mine ? "  (YOU)" : ""), centre + new Vector2(0, -200), ForgeColours.Steel, 1f);
        if (_ranked && player != null)
            ComicText.Inked(batch, small, $"RATING {(mine ? _game.Settings.OnlineRating : player.Rating > 0 ? player.Rating : Net.Rating.Start)}",
                centre + new Vector2(0, -176), ForgeColours.Steel * 0.8f, 0.85f);
        bool ready = player?.Ready == true;
        if (mine && !ready && _row == 0)
            ComicText.Inked(batch, small, "<                    >", centre + new Vector2(0, 175), ForgeColours.Molten, 1.2f);
        if (ready)
            ComicText.Extruded(batch, big, "READY", centre + new Vector2(0, -140), new Color(245, 236, 220), new Color(110, 6, 12), 0.5f, depth: 4, ink: 3);
    }

    private string NameOf(string? id) =>
        id == null ? "?" : id == Bracket.Bye ? "-" : _players.TryGetValue(id, out var p) ? p.Name : "(gone)";

    private void DrawTournament(SpriteBatch batch, BitmapFont small, BitmapFont big, float w, float h)
    {
        ComicText.Inked(batch, small, $"ROOM {_code}   {_players.Count}/8 PLAYERS", new Vector2(240, 105), ForgeColours.Steel * 0.8f, 0.85f);

        // the players
        int row = 0;
        foreach (var (id, player) in _players.OrderBy(p => p.Key != _room!.HostId))
        {
            var fighter = player.Fighter == null ? null : _assets.FindCharacter(player.Fighter);
            string tags = (id == _room!.HostId ? "  HOST" : "") + (id == _room.MyId ? "  (YOU)" : "") + (player.InFight ? "  FIGHTING" : "");
            string line = $"{player.Name}   {fighter?.DisplayName.ToUpperInvariant() ?? "-"}{tags}";
            ComicText.InkedLeft(batch, small, line, new Vector2(60, 134 + row * 44), id == _room.MyId ? Color.White : ForgeColours.Steel, 0.95f);
            row++;
        }

        // your fighter, the host's controls
        var mine = _assets.FindCharacter(MyFighterId);
        string pickLabel = $"YOUR FIGHTER   <  {mine?.DisplayName.ToUpperInvariant()}  >";
        ComicText.Inked(batch, small, pickLabel, new Vector2(240, h - 260), _row == 0 ? ForgeColours.Molten : ForgeColours.Steel, 1f);
        if (IsHost && _phase != Phase.Running)
        {
            string format = _format == BracketFormat.DoubleElimination ? "DOUBLE ELIMINATION" : "SINGLE ELIMINATION";
            ComicText.Inked(batch, small, $"FORMAT   {format}", new Vector2(240, h - 211), Color.White, 0.95f);
            ComicText.Inked(batch, small, _phase == Phase.Finished ? "NEW TOURNAMENT" : "START THE TOURNAMENT",
                new Vector2(240, h - 163), Color.White, 0.95f);
        }

        // the right-hand side: who's next, the bracket, or the champion
        float cx = (470 + w - 40) / 2;
        if (_bracket == null || _phase == Phase.Lobby)
        {
            string format = _format == BracketFormat.DoubleElimination ? "DOUBLE ELIMINATION" : "SINGLE ELIMINATION";
            ComicText.Inked(batch, small, format, new Vector2(cx, 170), ForgeColours.Steel, 1.1f);
            ComicText.Inked(batch, small, IsHost ? "Start when everyone's in" : "Waiting for the host to start" + new string('.', (int)(_tick / 15 % 4)),
                new Vector2(cx, 210), ForgeColours.Steel * 0.8f, 1f);
            if (mine != null)
                _assets.Portraits.Draw(batch, mine, 1, new Vector2(cx, h - 160), 3f, _tick, false, Color.White);
            return;
        }

        if (_bracket.Champion is { } champion)
        {
            ComicText.Inked(batch, small, "CHAMPION", new Vector2(cx, 170), ForgeColours.Steel, 1.1f);
            ComicText.Extruded(batch, big, NameOf(champion).ToUpperInvariant(), new Vector2(cx, 240), Color.White, new Color(110, 6, 12), 0.8f, depth: 6, ink: 3);
            var standings = _bracket.Standings();
            for (int i = 0; i < standings.Count && i < 8; i++)
                ComicText.Inked(batch, small, $"{i + 1}.  {NameOf(standings[i])}", new Vector2(cx, 310 + i * 30), i == 0 ? ForgeColours.Molten : ForgeColours.Steel, 0.95f);
            return;
        }

        var next = _bracket.Next();
        string nextLine = next == null ? "WAITING FOR RESULTS" : $"{next.Round}:   {NameOf(next.P1)}  VS  {NameOf(next.P2)}";
        ComicText.Inked(batch, small, (_playing >= 0 || (next != null && _players.TryGetValue(next.P1!, out var np) && np.InFight) ? "NOW  " : "NEXT UP  ") + nextLine,
            new Vector2(cx, 150), ForgeColours.Molten, 1f);

        // the bracket: winners on the left, losers on the right, byes left out
        var shown = _bracket.Matches.Where(m => m.P1 != Bracket.Bye && m.P2 != Bracket.Bye).ToList();
        DrawMatches(batch, small, shown.Where(m => !m.Losers).ToList(), 490, 190);
        DrawMatches(batch, small, shown.Where(m => m.Losers).ToList(), 490 + (w - 530) / 2, 190);
    }

    private void DrawMatches(SpriteBatch batch, BitmapFont small, List<BracketMatch> matches, float x, float y)
    {
        string? round = null;
        foreach (var match in matches)
        {
            if (y > CherryForgeGame.CanvasHeight - 170)
                break;
            if (match.Round != round)
            {
                round = match.Round;
                ComicText.InkedLeft(batch, small, round, new Vector2(x, y), ForgeColours.Steel * 0.7f, 0.7f, 1f);
                y += 20;
            }
            string line = $"{NameOf(match.P1)}  vs  {NameOf(match.P2)}" + (match.Winner is { } win ? $"   > {NameOf(win)}" : "");
            var colour = match.Done ? ForgeColours.Steel * 0.6f : match.Ready ? Color.White : ForgeColours.Steel * 0.85f;
            ComicText.InkedLeft(batch, small, line, new Vector2(x + 10, y), colour, 0.8f, 1f);
            y += 24;
        }
    }
}

// What a fight needs to be played online: the link to the opponent, which side we are, where to go back to,
// whether it's a tournament match, the fight's number, and (for P1) how to send it out to everyone watching.
public sealed record OnlineFight(INetLink Link, int LocalPlayer, LiveFireScreen Lobby, string P1Name, string P2Name,
    bool P1Simple, bool P2Simple, bool Tournament, int Fight, Action<byte[]>? Watchers);

// What watching someone else's fight needs: the feed from its P1, the fight's number, and where to go back to
public sealed record WatchFight(INetLink Feed, int Match, LiveFireScreen Lobby, string P1Name, string P2Name,
    bool P1Simple, bool P2Simple);
