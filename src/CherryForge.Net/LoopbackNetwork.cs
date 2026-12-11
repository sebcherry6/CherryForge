namespace CherryForge.Net;

// A pretend network in memory, for the tests: two links joined together, with as much lag, jitter and
// lost messages as you like. Time moves on when Step is called (once a tick).
public sealed class LoopbackNetwork
{
    private readonly Random _random;
    private long _now;

    public LoopbackNetwork(int latency = 0, int jitter = 0, double loss = 0, int seed = 1)
    {
        Latency = latency;
        Jitter = jitter;
        Loss = loss;
        _random = new Random(seed);
        A = new Link(this);
        B = new Link(this);
        A.Other = B;
        B.Other = A;
    }

    // ticks a message takes to arrive, give or take Jitter; Loss is the chance one never does
    public int Latency { get; set; }
    public int Jitter { get; set; }
    public double Loss { get; set; }

    public Link A { get; }
    public Link B { get; }

    public void Step() => _now++;

    // cut the wire: both sides see the other go
    public void Disconnect()
    {
        A.PeerPresent = false;
        B.PeerPresent = false;
    }

    public sealed class Link : INetLink
    {
        private readonly LoopbackNetwork _network;
        private readonly List<(long Arrives, long Order, byte[] Message)> _incoming = new();
        private long _order;

        internal Link(LoopbackNetwork network) => _network = network;

        internal Link Other { get; set; } = null!;

        public bool Connected => true;
        public bool PeerPresent { get; internal set; } = true;
        public int Sent { get; private set; }

        public void Send(byte[] message)
        {
            Sent++;
            if (!PeerPresent || _network._random.NextDouble() < _network.Loss)
                return;
            long arrives = _network._now + _network.Latency + (_network.Jitter > 0 ? _network._random.Next(_network.Jitter + 1) : 0);
            Other._incoming.Add((arrives, Other._order++, message));
        }

        public bool TryReceive(out byte[] message)
        {
            // the earliest that's arrived (messages can overtake each other with jitter, like the real thing)
            int best = -1;
            for (int i = 0; i < _incoming.Count; i++)
                if (_incoming[i].Arrives <= _network._now && (best < 0 || _incoming[i].Order < _incoming[best].Order))
                    best = i;
            if (best < 0)
            {
                message = Array.Empty<byte>();
                return false;
            }
            message = _incoming[best].Message;
            _incoming.RemoveAt(best);
            return true;
        }
    }
}
