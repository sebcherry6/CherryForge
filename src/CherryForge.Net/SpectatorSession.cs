using CherryForge.Core.Fight;

namespace CherryForge.Net;

// Watching someone else's online fight. The fight's P1 sends everyone else both players' final inputs as
// they're settled; this plays them through its own copy of the match a few frames behind, so a hiccup in
// the feed doesn't stop the picture. If it falls well behind it runs two frames a tick to catch up.
public sealed class SpectatorSession
{
    // how far behind the newest frame it likes to stay
    public const int Cushion = 8;
    private const int CatchUpAbove = 40;

    private readonly Match _match;
    private readonly INetLink _feed;
    private readonly int _matchNumber;
    private readonly List<(InputButtons P1, InputButtons P2)> _frames = new();
    private bool _started;

    public SpectatorSession(Match match, INetLink feed, int matchNumber)
    {
        _match = match;
        _feed = feed;
        _matchNumber = matchNumber;
    }

    public Match Match => _match;
    public int Frame { get; private set; }
    public int Received => _frames.Count;
    public int Behind => _frames.Count - Frame;

    // everything played so far, for saving the replay
    public IReadOnlyList<(InputButtons P1, InputButtons P2)> Played => _frames.GetRange(0, Frame);

    // lobby messages from the player sending the feed, and whether one says they've left this fight
    public List<LobbyMessage> LobbyMessages { get; } = new();
    public bool FeedLeft => LobbyMessages.Any(m => m.Kind == "leave" || m.Fight == _matchNumber);

    // once a tick: how many frames it ran (0 while waiting for the feed)
    public int Advance()
    {
        Receive();
        if (!_started)
        {
            if (Behind < Cushion)
                return 0;
            _started = true;
        }
        int run = Behind > CatchUpAbove ? 2 : Behind > 0 ? 1 : 0;
        for (int i = 0; i < run; i++)
        {
            var (p1, p2) = _frames[Frame];
            _match.Tick(new FighterInput(p1), new FighterInput(p2));
            Frame++;
        }
        return run;
    }

    private void Receive()
    {
        while (_feed.TryReceive(out var message))
        {
            if (Packets.ReadWatch(message, out int number, out int first, out var frames))
            {
                if (number != _matchNumber || first > _frames.Count)
                    continue;
                // the feed's in order, but a resend can overlap what's here already
                for (int i = Math.Max(0, _frames.Count - first); i < frames.Length; i++)
                    _frames.Add(frames[i]);
            }
            else if (Packets.ReadLobby(message) is { } lobby)
                LobbyMessages.Add(lobby);
        }
    }
}

// The other end: P1 sending the final frames out to everyone watching
public sealed class SpectatorFeed
{
    private readonly int _matchNumber;
    private int _sentUpTo = -1;

    public SpectatorFeed(int matchNumber) => _matchNumber = matchNumber;

    // sends whatever's newly final, in chunks
    public void Send(RollbackSession session, Action<byte[]> broadcast)
    {
        int final = session.FinalFrame;
        while (_sentUpTo < final)
        {
            int first = _sentUpTo + 1;
            int count = Math.Min(final - _sentUpTo, Packets.MaxWatchFrames);
            var frames = new (InputButtons, InputButtons)[count];
            for (int i = 0; i < count; i++)
                frames[i] = session.FinalInputs(first + i);
            broadcast(Packets.Watch(_matchNumber, first, frames));
            _sentUpTo += count;
        }
    }
}
