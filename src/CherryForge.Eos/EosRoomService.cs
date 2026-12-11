#if EOS_SDK
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CherryForge.Net;
using Epic.OnlineServices;
using Epic.OnlineServices.Connect;
using Epic.OnlineServices.Lobby;
using Epic.OnlineServices.Logging;
using Epic.OnlineServices.P2P;
using Epic.OnlineServices.Platform;

namespace CherryForge.Eos;

// Live Fire rooms on Epic Online Services.
//
//   Sign-in   anonymous: a Device ID made on first run and kept by Epic, so nobody needs an Epic account.
//             Epic gives back a ProductUserId, the same kind whichever store the game came from - that's
//             what makes it crossplay.
//   Rooms     EOS lobbies (2 members for a duel, up to 8 for a tournament, in our own bucket) with
//             attributes: CODE (the 4 letters), PUBLIC (shows in the open rooms list), NAME (the host),
//             TOURNAMENT and VERSION (so mismatched games don't meet).
//   Messages  P2P packets between every pair of members. Epic tries a direct connection and relays through
//             its own servers when routers get in the way, so nobody forwards ports and IPs stay hidden.
//
// Everything Epic does happens inside Tick, on the game's thread, and the SDK mustn't be touched from any
// other thread. So the public methods queue their work for the next Update, and the callbacks finish it
// there too.
internal sealed class EosRoomService : IRoomService
{
    private const string Bucket = "cherryforge:1";
    private const long Version = 2;
    private const string CodeKey = "CODE";
    private const string PublicKey = "PUBLIC";
    private const string NameKey = "NAME";
    private const string VersionKey = "VERSION";
    private const string TournamentKey = "TOURNAMENT";

    private static readonly SocketId Socket = new() { SocketName = "CherryForge" };

    private readonly PlatformInterface _platform;
    private readonly ConnectInterface _connect;
    private readonly LobbyInterface _lobbies;
    private readonly P2PInterface _p2p;
    private readonly ConcurrentQueue<Action> _queue = new();
    private readonly byte[] _buffer = new byte[P2PInterface.MAX_PACKET_SIZE];

    private ProductUserId? _me;
    private Task<ProductUserId>? _signingIn;
    private string _name = "Fighter";
    private bool _listening;
    private EosRoom? _room;
    private bool _disposed;

    private EosRoomService(PlatformInterface platform)
    {
        _platform = platform;
        _connect = platform.GetConnectInterface();
        _lobbies = platform.GetLobbyInterface();
        _p2p = platform.GetP2PInterface();
    }

    public string Name => "EPIC ONLINE (CROSSPLAY)";

    public static EosRoomService? Start(EosConfig config, string productVersion, out string problem)
    {
        problem = "";
        var init = new InitializeOptions { ProductName = "CherryForge", ProductVersion = productVersion };
        var started = PlatformInterface.Initialize(ref init);
        if (started != Result.Success && started != Result.AlreadyConfigured)
        {
            problem = $"Epic Online Services wouldn't start ({started})";
            return null;
        }

        LoggingInterface.SetLogLevel(LogCategory.AllCategories, LogLevel.Warning);
        LoggingInterface.SetCallback(WriteLog);

        var cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CherryForge", "eos");
        Directory.CreateDirectory(cache);
        var options = new Options
        {
            ProductId = config.ProductId,
            SandboxId = config.SandboxId,
            DeploymentId = config.DeploymentId,
            ClientCredentials = new ClientCredentials { ClientId = config.ClientId, ClientSecret = config.ClientSecret },
            IsServer = false,
            // no Epic overlay - we don't use Epic accounts, and it'd hook the game's window
            Flags = PlatformFlags.DisableOverlay | PlatformFlags.DisableSocialOverlay,
            CacheDirectory = cache
        };
        var platform = PlatformInterface.Create(ref options);
        if (platform == null)
        {
            problem = "Epic Online Services wouldn't start - check the IDs in eos.json";
            return null;
        }
        return new EosRoomService(platform);
    }

    // warnings and errors from the SDK, for when something won't connect
    private static void WriteLog(ref LogMessage message)
    {
        try
        {
            var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CherryForge", "eos.log");
            File.AppendAllText(path, $"{DateTime.Now:HH:mm:ss} {message.Level} {message.Category}: {message.Message}{Environment.NewLine}");
        }
        catch (IOException)
        {
        }
    }

    // ---- once a tick ------------------------------------------------------------------------------

    public void Update()
    {
        if (_disposed)
            return;
        _platform.Tick();
        while (_queue.TryDequeue(out var work))
            work();
        ReceivePackets();
    }

    private void ReceivePackets()
    {
        if (_me == null)
            return;
        var options = new ReceivePacketOptions { LocalUserId = _me, MaxDataSizeBytes = P2PInterface.MAX_PACKET_SIZE };
        for (int i = 0; i < 256; i++)
        {
            ProductUserId from = null!;
            SocketId socket = default;
            var result = _p2p.ReceivePacket(ref options, ref from, ref socket, out _, new ArraySegment<byte>(_buffer), out uint length);
            if (result != Result.Success)
                break;
            if (_room != null && _room.Contains(from))
                _room.Receive(from, _buffer.AsSpan(0, (int)length).ToArray());
        }
    }

    // runs work on the game's thread at the next Update; whatever comes back after the caller has given up
    // gets cleaned up
    private Task<T> OnGameThread<T>(Func<Task<T>> work, CancellationToken token, Action<T>? discard = null)
    {
        var result = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var registration = token.Register(() => result.TrySetCanceled(token));
        _queue.Enqueue(async () =>
        {
            try
            {
                var value = await work();
                if (!result.TrySetResult(value))
                    discard?.Invoke(value);
            }
            catch (Exception e)
            {
                result.TrySetException(e);
            }
            finally
            {
                registration.Dispose();
            }
        });
        return result.Task;
    }

    // ---- the IRoomService side ----------------------------------------------------------------------

    public Task<RoomConnection> HostAsync(string name, RoomOptions options, CancellationToken token) =>
        OnGameThread(() => Host(name, options), token, Abandon);

    public Task<RoomConnection> JoinAsync(string code, string name, CancellationToken token) =>
        OnGameThread(() => Join(RoomCodes.Clean(code), name), token, Abandon);

    public Task<IReadOnlyList<RoomInfo>> ListAsync(CancellationToken token) =>
        OnGameThread(List, token);

    private static void Abandon(RoomConnection connection) => connection.Room.Dispose();

    private async Task<RoomConnection> Host(string name, RoomOptions options)
    {
        var me = await SignIn(name);
        Leave(_room);

        // a code nobody else is using right now
        string code = RoomCodes.New();
        for (int i = 0; i < 5; i++)
        {
            var clash = await Search(me, 1, (CodeKey, code, ComparisonOp.Equal));
            Release(clash);
            if (clash.Count == 0)
                break;
            code = RoomCodes.New();
        }

        var create = new CreateLobbyOptions
        {
            LocalUserId = me,
            MaxLobbyMembers = (uint)options.MaxPlayers,
            PermissionLevel = LobbyPermissionLevel.Publicadvertised,
            PresenceEnabled = false,
            AllowInvites = false,
            BucketId = Bucket,
            // the host is P1 and runs the room; if they go, the room goes
            DisableHostMigration = true,
            EnableRTCRoom = false
        };
        var made = await Call<CreateLobbyCallbackInfo>(done =>
            _lobbies.CreateLobby(ref create, null, (ref CreateLobbyCallbackInfo info) => done(info, info.ResultCode)));
        if (made.ResultCode != Result.Success)
            throw new RoomException($"Epic couldn't make a room ({made.ResultCode})");
        string lobbyId = made.LobbyId;

        var modify = new UpdateLobbyModificationOptions { LocalUserId = me, LobbyId = lobbyId };
        var changes = _lobbies.UpdateLobbyModification(ref modify, out var modification);
        if (changes != Result.Success)
        {
            Destroy(me, lobbyId);
            throw new RoomException($"Epic couldn't set up the room ({changes})");
        }
        try
        {
            Add(modification, CodeKey, code);
            Add(modification, PublicKey, (bool?)options.Public);
            Add(modification, TournamentKey, (bool?)options.Tournament);
            Add(modification, NameKey, Short(name, 16));
            Add(modification, VersionKey, (long?)Version);
            var update = new UpdateLobbyOptions { LobbyModificationHandle = modification };
            var updated = await Call<UpdateLobbyCallbackInfo>(done =>
                _lobbies.UpdateLobby(ref update, null, (ref UpdateLobbyCallbackInfo info) => done(info, info.ResultCode)));
            if (updated.ResultCode != Result.Success)
            {
                Destroy(me, lobbyId);
                throw new RoomException($"Epic couldn't set up the room ({updated.ResultCode})");
            }
        }
        finally
        {
            modification.Release();
        }

        _room = new EosRoom(this, lobbyId, me, me, host: true);
        return new RoomConnection(code, _room, options);
    }

    private async Task<RoomConnection> Join(string code, string name)
    {
        var me = await SignIn(name);
        Leave(_room);

        var found = await Search(me, 1, (CodeKey, code, ComparisonOp.Equal));
        if (found.Count == 0)
            throw new RoomException("There's no room with that code");
        var details = found[0];
        try
        {
            if (Number(details, VersionKey) != Version)
                throw new RoomException("That room's on a different version of CherryForge");
            var infoOptions = new LobbyDetailsCopyInfoOptions();
            details.CopyInfo(ref infoOptions, out var info);
            if (info is { AvailableSlots: 0 })
                throw new RoomException("That room's full");
            var options = new RoomOptions(Flag(details, PublicKey), Flag(details, TournamentKey), (int)(info?.MaxMembers ?? 2));

            var ownerOptions = new LobbyDetailsGetLobbyOwnerOptions();
            var owner = details.GetLobbyOwner(ref ownerOptions);

            var join = new JoinLobbyOptions { LobbyDetailsHandle = details, LocalUserId = me, PresenceEnabled = false };
            var joined = await Call<JoinLobbyCallbackInfo>(done =>
                _lobbies.JoinLobby(ref join, null, (ref JoinLobbyCallbackInfo info) => done(info, info.ResultCode)));
            if (joined.ResultCode == Result.LobbyTooManyPlayers)
                throw new RoomException("That room's full");
            if (joined.ResultCode != Result.Success)
                throw new RoomException($"Couldn't get into that room ({joined.ResultCode})");

            _room = new EosRoom(this, joined.LobbyId, me, owner, host: false);
            AddMembersAlreadyIn(_room);
            return new RoomConnection(code, _room, options);
        }
        finally
        {
            details.Release();
        }
    }

    private async Task<IReadOnlyList<RoomInfo>> List()
    {
        var me = await SignIn(_name);
        var found = await Search(me, 30,
            (PublicKey, (bool?)true, ComparisonOp.Equal),
            (VersionKey, (long?)Version, ComparisonOp.Equal),
            (LobbyInterface.SEARCH_MINSLOTSAVAILABLE, (long?)1, ComparisonOp.Greaterthanorequal));
        var rooms = new List<RoomInfo>();
        foreach (var details in found)
        {
            var count = new LobbyDetailsGetMemberCountOptions();
            var infoOptions = new LobbyDetailsCopyInfoOptions();
            details.CopyInfo(ref infoOptions, out var info);
            var code = Text(details, CodeKey);
            if (code != null)
                rooms.Add(new RoomInfo(code, Text(details, NameKey), (int)details.GetMemberCount(ref count),
                    (int)(info?.MaxMembers ?? 2), Flag(details, TournamentKey)));
        }
        Release(found);
        return rooms;
    }

    // ---- signing in ---------------------------------------------------------------------------------

    private Task<ProductUserId> SignIn(string name)
    {
        _name = name;
        if (_me != null)
            return Task.FromResult(_me);
        return _signingIn ??= SignInFresh(name);
    }

    private async Task<ProductUserId> SignInFresh(string name)
    {
        try
        {
            // the anonymous account for this PC; already made after the first run, which is fine
            var device = new CreateDeviceIdOptions { DeviceModel = "PC" };
            var created = await Call<CreateDeviceIdCallbackInfo>(done =>
                _connect.CreateDeviceId(ref device, null, (ref CreateDeviceIdCallbackInfo info) => done(info, info.ResultCode)));
            if (created.ResultCode != Result.Success && created.ResultCode != Result.DuplicateNotAllowed)
                throw new RoomException($"Couldn't sign in to Epic ({created.ResultCode})");

            var login = new LoginOptions
            {
                Credentials = new Credentials { Type = ExternalCredentialType.DeviceidAccessToken, Token = null },
                UserLoginInfo = new UserLoginInfo { DisplayName = Short(name, ConnectInterface.USERLOGININFO_DISPLAYNAME_MAX_LENGTH) }
            };
            var result = await Call<LoginCallbackInfo>(done =>
                _connect.Login(ref login, null, (ref LoginCallbackInfo info) => done(info, info.ResultCode)));

            ProductUserId me;
            if (result.ResultCode == Result.InvalidUser)
            {
                // first time on this PC: make the game account
                var create = new CreateUserOptions { ContinuanceToken = result.ContinuanceToken };
                var made = await Call<CreateUserCallbackInfo>(done =>
                    _connect.CreateUser(ref create, null, (ref CreateUserCallbackInfo info) => done(info, info.ResultCode)));
                if (made.ResultCode != Result.Success)
                    throw new RoomException($"Couldn't sign in to Epic ({made.ResultCode})");
                me = made.LocalUserId;
            }
            else if (result.ResultCode == Result.NoConnection)
                throw new RoomException("Can't reach Epic - are you online?");
            else if (result.ResultCode != Result.Success)
                throw new RoomException($"Couldn't sign in to Epic ({result.ResultCode})");
            else
                me = result.LocalUserId;

            _me = me;
            Listen(me);
            return me;
        }
        finally
        {
            _signingIn = null;
        }
    }

    // the notifications, set up once we have someone signed in
    private void Listen(ProductUserId me)
    {
        if (_listening)
            return;
        _listening = true;

        // the sign-in runs out after a while; sign in again before it does
        var expiry = new AddNotifyAuthExpirationOptions();
        _connect.AddNotifyAuthExpiration(ref expiry, null, (ref AuthExpirationCallbackInfo info) =>
        {
            _me = null;
            _ = SignIn(_name);
        });

        var requests = new AddNotifyPeerConnectionRequestOptions { LocalUserId = me, SocketId = Socket };
        _p2p.AddNotifyPeerConnectionRequest(ref requests, null, (ref OnIncomingConnectionRequestInfo info) =>
        {
            // only people in our room
            if (_room != null && _room.Contains(info.RemoteUserId))
                Accept(info.RemoteUserId);
        });

        var members = new AddNotifyLobbyMemberStatusReceivedOptions();
        _lobbies.AddNotifyLobbyMemberStatusReceived(ref members, null, (ref LobbyMemberStatusReceivedCallbackInfo info) =>
            OnMemberStatus(info.LobbyId, info.TargetUserId, info.CurrentStatus));
    }

    private void Accept(ProductUserId who)
    {
        if (_me == null)
            return;
        var accept = new AcceptConnectionOptions { LocalUserId = _me, RemoteUserId = who, SocketId = Socket };
        _p2p.AcceptConnection(ref accept);
    }

    private void OnMemberStatus(string lobbyId, ProductUserId who, LobbyMemberStatus status)
    {
        var room = _room;
        if (room == null || lobbyId != room.LobbyId)
            return;

        if (who == room.Me)
        {
            if (status is LobbyMemberStatus.Kicked or LobbyMemberStatus.Closed)
                room.Close("The room closed");
            return;
        }

        switch (status)
        {
            case LobbyMemberStatus.Joined:
                room.MemberJoined(who, null);
                Accept(who); // so their packets come straight in, whoever connects first
                break;
            case LobbyMemberStatus.Left or LobbyMemberStatus.Disconnected or LobbyMemberStatus.Kicked:
                CloseConnection(who);
                // the host going ends the room (host migration's off); anyone else just goes
                if (who == room.Owner)
                    room.Close("The host closed the room");
                else
                    room.MemberLeft(who);
                break;
            case LobbyMemberStatus.Closed:
                room.Close("The room closed");
                break;
        }
    }

    // after joining: everyone who was already there
    private void AddMembersAlreadyIn(EosRoom room)
    {
        var copy = new CopyLobbyDetailsHandleOptions { LobbyId = room.LobbyId, LocalUserId = room.Me };
        if (_lobbies.CopyLobbyDetailsHandle(ref copy, out var details) != Result.Success || details == null)
        {
            room.MemberJoined(room.Owner, null);
            return;
        }
        try
        {
            var countOptions = new LobbyDetailsGetMemberCountOptions();
            uint count = details.GetMemberCount(ref countOptions);
            for (uint i = 0; i < count; i++)
            {
                var at = new LobbyDetailsGetMemberByIndexOptions { MemberIndex = i };
                var member = details.GetMemberByIndex(ref at);
                if (member != null && member != room.Me)
                {
                    room.MemberJoined(member, null);
                    Accept(member);
                }
            }
        }
        finally
        {
            details.Release();
        }
    }

    // ---- talking to the other player ---------------------------------------------------------------

    internal void SendTo(ProductUserId peer, byte[] message)
    {
        if (_me == null || message.Length == 0 || message.Length > P2PInterface.MAX_PACKET_SIZE)
            return;
        var send = new SendPacketOptions
        {
            LocalUserId = _me,
            RemoteUserId = peer,
            SocketId = Socket,
            Channel = 0,
            Data = new ArraySegment<byte>(message),
            // queued until the connection's up, so the first hello isn't lost
            AllowDelayedDelivery = true,
            // the fight resends its inputs and checksums itself; everything else (the lobby, the spectators'
            // feed) has to arrive, in order
            Reliability = message[0] is Packets.InputsKind or Packets.ChecksumKind
                ? PacketReliability.UnreliableUnordered
                : PacketReliability.ReliableOrdered
        };
        _p2p.SendPacket(ref send);
    }

    private void CloseConnection(ProductUserId who)
    {
        if (_me == null)
            return;
        var close = new CloseConnectionOptions { LocalUserId = _me, RemoteUserId = who, SocketId = Socket };
        _p2p.CloseConnection(ref close);
    }

    // leaving the room: the host closes it, anyone else just goes
    internal void Leave(EosRoom? room)
    {
        if (room == null)
            return;
        var users = new List<ProductUserId>(room.Users);
        room.Close(null);
        if (_room == room)
            _room = null;
        if (_me == null || _disposed)
            return;
        foreach (var user in users)
            CloseConnection(user);
        if (room.Host)
            Destroy(_me, room.LobbyId);
        else
        {
            var leave = new LeaveLobbyOptions { LocalUserId = _me, LobbyId = room.LobbyId };
            _lobbies.LeaveLobby(ref leave, null, (ref LeaveLobbyCallbackInfo info) => { });
        }
    }

    // from the room's Dispose - queued for the next Update
    internal void LeaveLater(EosRoom room) => _queue.Enqueue(() => Leave(room));

    private void Destroy(ProductUserId me, string lobbyId)
    {
        var destroy = new DestroyLobbyOptions { LocalUserId = me, LobbyId = lobbyId };
        _lobbies.DestroyLobby(ref destroy, null, (ref DestroyLobbyCallbackInfo info) => { });
    }

    // ---- lobby helpers ------------------------------------------------------------------------------

    private async Task<List<LobbyDetails>> Search(ProductUserId me, uint most, params (string Key, AttributeDataValue Value, ComparisonOp Op)[] filters)
    {
        var results = new List<LobbyDetails>();
        var create = new CreateLobbySearchOptions { MaxResults = most };
        var made = _lobbies.CreateLobbySearch(ref create, out var search);
        if (made != Result.Success)
            throw new RoomException($"Epic couldn't search for rooms ({made})");
        try
        {
            // only CherryForge rooms
            var bucket = new LobbySearchSetParameterOptions
            {
                Parameter = new AttributeData { Key = LobbyInterface.SEARCH_BUCKET_ID, Value = Bucket },
                ComparisonOp = ComparisonOp.Equal
            };
            search.SetParameter(ref bucket);
            foreach (var (key, value, op) in filters)
            {
                var parameter = new LobbySearchSetParameterOptions
                {
                    Parameter = new AttributeData { Key = key, Value = value },
                    ComparisonOp = op
                };
                search.SetParameter(ref parameter);
            }

            var find = new LobbySearchFindOptions { LocalUserId = me };
            var found = await Call<LobbySearchFindCallbackInfo>(done =>
                search.Find(ref find, null, (ref LobbySearchFindCallbackInfo info) => done(info, info.ResultCode)));
            if (found.ResultCode == Result.NotFound)
                return results;
            if (found.ResultCode != Result.Success)
                throw new RoomException($"Epic couldn't search for rooms ({found.ResultCode})");

            var countOptions = new LobbySearchGetSearchResultCountOptions();
            uint count = search.GetSearchResultCount(ref countOptions);
            for (uint i = 0; i < count; i++)
            {
                var copy = new LobbySearchCopySearchResultByIndexOptions { LobbyIndex = i };
                if (search.CopySearchResultByIndex(ref copy, out var details) == Result.Success && details != null)
                    results.Add(details);
            }
            return results;
        }
        finally
        {
            search.Release();
        }
    }

    private static void Release(List<LobbyDetails> found)
    {
        foreach (var details in found)
            details.Release();
    }

    private static void Add(LobbyModification modification, string key, AttributeDataValue value)
    {
        var add = new LobbyModificationAddAttributeOptions
        {
            Attribute = new AttributeData { Key = key, Value = value },
            Visibility = LobbyAttributeVisibility.Public
        };
        var result = modification.AddAttribute(ref add);
        if (result != Result.Success)
            throw new RoomException($"Epic couldn't set up the room ({result})");
    }

    private static string? Text(LobbyDetails details, string key)
    {
        var copy = new LobbyDetailsCopyAttributeByKeyOptions { AttrKey = key };
        if (details.CopyAttributeByKey(ref copy, out var attribute) != Result.Success)
            return null;
        return attribute?.Data?.Value.AsUtf8?.ToString();
    }

    private static bool Flag(LobbyDetails details, string key)
    {
        var copy = new LobbyDetailsCopyAttributeByKeyOptions { AttrKey = key };
        if (details.CopyAttributeByKey(ref copy, out var attribute) != Result.Success)
            return false;
        return attribute?.Data?.Value.AsBool ?? false;
    }

    private static long? Number(LobbyDetails details, string key)
    {
        var copy = new LobbyDetailsCopyAttributeByKeyOptions { AttrKey = key };
        if (details.CopyAttributeByKey(ref copy, out var attribute) != Result.Success)
            return null;
        return attribute?.Data?.Value.AsInt64;
    }

    private static string Short(string text, int most)
    {
        text = string.IsNullOrWhiteSpace(text) ? "Fighter" : text.Trim();
        return text.Length <= most ? text : text[..most];
    }

    // An Epic call as a Task. Each one's callback hands back its info and result; results that only mean
    // "still going" are skipped. Finishes inside Tick, so whatever awaits it carries on on the game's thread.
    private static Task<T> Call<T>(Action<Action<T, Result>> start)
    {
        var done = new TaskCompletionSource<T>();
        start((info, result) =>
        {
            if (Common.IsOperationComplete(result))
                done.TrySetResult(info);
        });
        return done.Task;
    }

    // ---- shutting down ------------------------------------------------------------------------------

    // Epic can only be started once per run, so this is for when the game closes
    public void Dispose()
    {
        if (_disposed)
            return;
        Leave(_room);
        // a couple of ticks so leaving the room actually gets sent
        for (int i = 0; i < 10; i++)
        {
            _platform.Tick();
            Thread.Sleep(10);
        }
        _disposed = true;
        _platform.Release();
        PlatformInterface.Shutdown();
    }
}
#endif
