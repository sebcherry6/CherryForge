using CherryForge.Core.Fight;

namespace CherryForge.Net;

// Rollback netcode for one side of an online fight.
//
// Each tick the local player's input is sent straight away but used a couple of frames later (input delay),
// which hides small pings completely. For the other player, whatever hasn't arrived yet is guessed - they're
// still holding what they last held - and the fight runs on. When their real input turns up and it wasn't
// what was guessed, the fight is wound back to that frame (Match.Restore), and played forward again with the
// right inputs, all inside one tick, so all anyone sees is a small correction.
//
// If the other side falls too far behind (more than MaxPrediction frames unconfirmed), this side waits for
// them instead of guessing further - that's what keeps the two games in step. Every so often both send a
// checksum of a frame they've both finished, so if the games ever do drift apart it's noticed.
public sealed class RollbackSession
{
    public const int InputDelay = 2;
    public const int MaxPrediction = 8;
    public const int ChecksumEvery = 60;

    // how many frames of everything are kept (a lot more than can ever be rolled back)
    private const int Window = 128;

    private readonly Match _match;
    private readonly INetLink _link;

    private readonly InputButtons[] _local = new InputButtons[Window];
    private readonly InputButtons[] _remote = new InputButtons[Window];
    private readonly int[] _remoteFrame = new int[Window];          // which frame each remote slot holds
    private readonly InputButtons[] _used = new InputButtons[Window]; // the remote input a frame was run with
    private readonly MatchSnapshot?[] _saved = new MatchSnapshot?[Window];
    private readonly uint[] _checksums = new uint[Window];
    private readonly int[] _checksumFrame = new int[Window];
    private readonly Dictionary<int, uint> _theirChecksums = new();
    private readonly Dictionary<int, uint> _myChecksums = new();

    private int _firstWrong = int.MaxValue;   // the earliest frame that ran on a wrong guess
    private int _theirAck = -1;               // the newest of our frames they've got
    private int _lastChecksumSent = -1;
    private readonly int _fight;

    // fight = this fight's number in the room, if it has one: then only a message saying the other player's
    // left this fight ends it (a late message from the room before it started doesn't)
    public RollbackSession(Match match, INetLink link, int localPlayer, int fight = 0)
    {
        _fight = fight;
        if (localPlayer is not (1 or 2))
            throw new ArgumentOutOfRangeException(nameof(localPlayer));
        _match = match;
        _link = link;
        LocalPlayer = localPlayer;
        Array.Fill(_remoteFrame, -1);
        Array.Fill(_checksumFrame, -1);

        // both sides know nobody presses anything in the first few frames (that's the input delay)
        for (int f = 0; f < InputDelay; f++)
        {
            _local[f] = InputButtons.None;
            _remote[f] = InputButtons.None;
            _remoteFrame[f] = f;
        }
        LastRemoteFrame = InputDelay - 1;
    }

    public int LocalPlayer { get; }
    public Match Match => _match;

    // the next frame to run
    public int Frame { get; private set; }

    // every remote input up to here has arrived
    public int LastRemoteFrame { get; private set; }

    // the newest frame that's final: run with real inputs from both sides, never to be rolled back
    public int FinalFrame => Math.Min(LastRemoteFrame, Frame - 1);

    // for the on-screen readout
    public int RolledBackFrames { get; private set; }
    public int StalledTicks { get; private set; }
    public int FramesAhead => Frame - 1 - LastRemoteFrame;
    public bool Desynced { get; private set; }

    // lobby messages that turned up mid-fight: the other player saying they've left this fight (or the room)
    public List<LobbyMessage> LobbyMessages { get; } = new();
    public bool PeerLeftFight => LobbyMessages.Any(m => m.Kind == "leave" || _fight == 0 || m.Fight == _fight);
    public int DesyncFrame { get; private set; } = -1;

    // Called once a tick with what the local player is pressing. Returns false if it had to wait for the
    // other side this tick (nothing ran; call again next tick with the same input).
    public bool Advance(InputButtons localInput)
    {
        Receive();

        if (Frame - LastRemoteFrame > MaxPrediction)
        {
            // too far ahead: wait for them, but keep telling them what we've pressed
            StalledTicks++;
            SendInputs();
            return false;
        }

        int target = Frame + InputDelay;
        _local[target % Window] = localInput;
        SendInputs();

        if (_firstWrong < Frame)
            RollBack();

        Simulate(Frame);
        Frame++;
        SendChecksums();
        return true;
    }

    // both players' inputs for a frame that's final (up to FinalFrame, and not too long ago) - what replays
    // record and spectators are sent
    public (InputButtons P1, InputButtons P2) FinalInputs(int frame)
    {
        // (remote inputs up to half a window ahead are kept, so older slots may already be reused)
        if (frame > FinalFrame || frame < 0 || frame <= Frame - Window / 2)
            throw new ArgumentOutOfRangeException(nameof(frame), $"frame {frame} isn't final and kept");
        int slot = frame % Window;
        var local = _local[slot];
        var remote = _remote[slot];
        return LocalPlayer == 1 ? (local, remote) : (remote, local);
    }

    // the checksum of the fight after a frame, if it's still kept (for the tests)
    public uint? ChecksumAfter(int frame) =>
        _checksumFrame[frame % Window] == frame ? _checksums[frame % Window] : null;

    private void RollBack()
    {
        int from = _firstWrong;
        _firstWrong = int.MaxValue;
        var saved = _saved[from % Window] ?? throw new InvalidOperationException($"frame {from} wasn't kept");
        _match.Restore(saved);
        for (int f = from; f < Frame; f++)
        {
            Simulate(f);
            RolledBackFrames++;
        }
    }

    private void Simulate(int frame)
    {
        int slot = frame % Window;
        _saved[slot] = _match.Save();
        var remote = RemoteFor(frame);
        _used[slot] = remote;
        var local = _local[slot];
        var (p1, p2) = LocalPlayer == 1 ? (local, remote) : (remote, local);
        _match.Tick(new FighterInput(p1), new FighterInput(p2));
        _checksums[slot] = _match.Checksum();
        _checksumFrame[slot] = frame;
    }

    // their input for a frame: the real one if it's here, otherwise a guess - whatever they last held
    private InputButtons RemoteFor(int frame)
    {
        int slot = frame % Window;
        if (_remoteFrame[slot] == frame)
            return _remote[slot];
        return _remote[LastRemoteFrame % Window];
    }

    private void Receive()
    {
        while (_link.TryReceive(out var message))
        {
            if (Packets.ReadInputs(message, out int first, out var inputs, out int ack))
            {
                _theirAck = Math.Max(_theirAck, ack);
                for (int i = 0; i < inputs.Length; i++)
                    Store(first + i, inputs[i]);
            }
            else if (Packets.ReadChecksum(message, out int frame, out uint checksum))
            {
                _theirChecksums[frame] = checksum;
                Compare(frame);
            }
            else if (Packets.ReadLobby(message) is { } lobby)
            {
                // they've gone back to the lobby - kept for the lobby screen to read
                LobbyMessages.Add(lobby);
            }
        }
    }

    private void Store(int frame, InputButtons input)
    {
        // too old to matter, or too far ahead to keep
        if (frame <= LastRemoteFrame - Window / 2 || frame >= Frame + Window / 2)
            return;
        int slot = frame % Window;
        if (_remoteFrame[slot] == frame)
            return;
        _remote[slot] = input;
        _remoteFrame[slot] = frame;

        // a frame we've already run on a guess, and the guess was wrong: it'll need running again
        if (frame < Frame && _used[slot] != input)
            _firstWrong = Math.Min(_firstWrong, frame);

        while (_remoteFrame[(LastRemoteFrame + 1) % Window] == LastRemoteFrame + 1)
            LastRemoteFrame++;
    }

    private void SendInputs()
    {
        // everything from the oldest frame they haven't got, up to the newest we've pressed
        int newest = Frame + InputDelay;
        int first = Math.Max(Math.Max(0, _theirAck + 1), newest - Packets.MaxInputs + 1);
        int count = newest - first + 1;
        if (count <= 0)
            return;
        var inputs = new InputButtons[count];
        for (int i = 0; i < count; i++)
            inputs[i] = _local[(first + i) % Window];
        _link.Send(Packets.Inputs(first, inputs, LastRemoteFrame));
    }

    private void SendChecksums()
    {
        // a checksum's only worth comparing once the frame's final on this side
        int final = FinalFrame;
        int next = (_lastChecksumSent / ChecksumEvery + 1) * ChecksumEvery;
        if (_lastChecksumSent < 0)
            next = ChecksumEvery;
        for (int frame = next; frame <= final; frame += ChecksumEvery)
        {
            _lastChecksumSent = frame;
            if (ChecksumAfter(frame) is not { } mine)
                continue;
            _myChecksums[frame] = mine;
            _link.Send(Packets.Checksum(frame, mine));
            Compare(frame);
        }
    }

    private void Compare(int frame)
    {
        if (!_myChecksums.TryGetValue(frame, out var mine) || !_theirChecksums.TryGetValue(frame, out var theirs))
            return;
        if (mine != theirs && !Desynced)
        {
            Desynced = true;
            DesyncFrame = frame;
        }
        _myChecksums.Remove(frame);
        _theirChecksums.Remove(frame);
    }
}
