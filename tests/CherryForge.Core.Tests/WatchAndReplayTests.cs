using CherryForge.Core.Fight;
using CherryForge.Net;
using static CherryForge.Core.Tests.TestFights;

namespace CherryForge.Core.Tests;

// Replays and spectating both play a fight from recorded inputs, so both depend on the fight coming out
// exactly the same the second time. Also: the room queues that keep each player's messages apart.
public class WatchAndReplayTests
{
    private static InputButtons Press(int player, int frame)
    {
        var rng = new Random(player * 7919 + frame / 5);
        var directions = new[] { InputButtons.None, InputButtons.Left, InputButtons.Right, InputButtons.Down, InputButtons.Up };
        var buttons = new[] { InputButtons.None, InputButtons.A, InputButtons.X, InputButtons.Z, InputButtons.B };
        return directions[rng.Next(directions.Length)] | (frame % 5 < 2 ? buttons[rng.Next(buttons.Length)] : InputButtons.None);
    }

    [Fact]
    public void A_saved_replay_plays_back_into_exactly_the_same_fight()
    {
        var match = NewMatch(Load("kiln"), Load("solder"));
        var recorder = new ReplayRecorder();
        for (int f = 0; f < 1200; f++)
        {
            var (p1, p2) = (Press(1, f), Press(2, f));
            match.Tick(new FighterInput(p1), new FighterInput(p2));
            recorder.Add(p1, p2);
        }

        var folder = Path.Combine(Path.GetTempPath(), "cherryforge-replays-" + Guid.NewGuid().ToString("N"));
        try
        {
            var path = recorder.Finish(new Replay { P1 = "kiln", P2 = "solder", Arena = "forge-floor" }).Save(folder);
            var loaded = Assert.IsType<Replay>(Replay.Load(path));
            Assert.Equal(1200, loaded.FrameCount);

            var again = NewMatch(Load("kiln"), Load("solder"));
            foreach (var (p1, p2) in loaded.Frames())
                again.Tick(new FighterInput(p1), new FighterInput(p2));
            Assert.Equal(match.Checksum(), again.Checksum());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Only_the_newest_replays_are_kept()
    {
        var folder = Path.Combine(Path.GetTempPath(), "cherryforge-replays-" + Guid.NewGuid().ToString("N"));
        try
        {
            for (int i = 0; i < Replay.MostKept + 5; i++)
            {
                var replay = new Replay { P1 = "temper", P2 = $"x{i}", When = DateTimeOffset.Now.AddMinutes(i) };
                replay.SetFrames(new[] { (InputButtons.A, InputButtons.B) });
                replay.Save(folder);
            }
            Assert.Equal(Replay.MostKept, Replay.List(folder).Count);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // a one-way pipe standing in for the room, from the fight's P1 to someone watching
    private sealed class Pipe : INetLink
    {
        public readonly Queue<byte[]> Messages = new();
        public bool Connected => true;
        public bool PeerPresent => true;
        public void Send(byte[] message) => Messages.Enqueue(message);
        public bool TryReceive(out byte[] message) => Messages.TryDequeue(out message!);
    }

    [Fact]
    public void Someone_watching_sees_exactly_the_fight_the_two_players_had()
    {
        var network = new LoopbackNetwork(latency: 4, jitter: 2, loss: 0.15, seed: 9);
        var one = new RollbackSession(NewMatch(Load("arc"), Load("hamon")), network.A, localPlayer: 1, fight: 7);
        var two = new RollbackSession(NewMatch(Load("arc"), Load("hamon")), network.B, localPlayer: 2, fight: 7);
        var pipe = new Pipe();
        var feed = new SpectatorFeed(7);
        var watcher = new SpectatorSession(NewMatch(Load("arc"), Load("hamon")), pipe, 7);

        var fighters = new Dictionary<int, uint>();
        var watched = new Dictionary<int, uint>();
        for (int tick = 0; tick < 3000 && watcher.Frame < 600; tick++)
        {
            bool ran = one.Frame < 700 && one.Advance(Press(1, one.Frame));
            if (two.Frame < 700)
                two.Advance(Press(2, two.Frame));
            network.Step();
            // a frame's checksum is only settled once any rollback over it has run, which happens on a tick
            // that wasn't spent waiting
            if (ran)
                for (int f = Math.Max(0, one.FinalFrame - 60); f <= one.FinalFrame; f++)
                    if (one.ChecksumAfter(f) is { } sum)
                        fighters[f] = sum;
            feed.Send(one, pipe.Send);

            if (watcher.Advance() > 0)
                watched[watcher.Frame - 1] = watcher.Match.Checksum();
        }

        Assert.True(watcher.Frame >= 600, $"only got to frame {watcher.Frame}");
        var both = watched.Keys.Intersect(fighters.Keys).ToList();
        Assert.True(both.Count > 400, $"only {both.Count} frames to compare");
        foreach (var frame in both)
            Assert.Equal(fighters[frame], watched[frame]);
    }

    [Fact]
    public void A_feed_from_another_fight_is_ignored()
    {
        var pipe = new Pipe();
        var watcher = new SpectatorSession(NewMatch(Load("temper"), Load("grind")), pipe, matchNumber: 2);
        pipe.Send(Packets.Watch(1, 0, Enumerable.Repeat((InputButtons.A, InputButtons.None), 50).ToArray()));
        for (int i = 0; i < 20; i++)
            Assert.Equal(0, watcher.Advance());
        Assert.Equal(0, watcher.Received);
    }

    [Fact]
    public void Watch_packets_survive_the_trip()
    {
        var frames = new[] { (InputButtons.A, InputButtons.Left), (InputButtons.None, InputButtons.Forge | InputButtons.Down) };
        Assert.True(Packets.ReadWatch(Packets.Watch(5, 300, frames), out int match, out int first, out var back));
        Assert.Equal((5, 300), (match, first));
        Assert.Equal(frames, back);
    }

    [Fact]
    public void Only_this_fights_leaving_message_ends_it()
    {
        var link = new Pipe();
        var session = new RollbackSession(NewMatch(Load("temper"), Load("grind")), link, localPlayer: 1, fight: 12);
        link.Messages.Enqueue(Packets.Lobby(new LobbyMessage("pick") { Fight = 11 }));
        session.Advance(InputButtons.None);
        Assert.False(session.PeerLeftFight);

        link.Messages.Enqueue(Packets.Lobby(new LobbyMessage("pick") { Fight = 12 }));
        session.Advance(InputButtons.None);
        Assert.True(session.PeerLeftFight);
    }

    // a room whose members are made up by the test
    private sealed class TestRoom : NetRoomBase
    {
        public readonly List<(string To, byte[] Data)> Sent = new();
        public override bool Connected => true;
        public override string MyId => "me";
        public override string HostId => "me";
        public override void Send(string to, byte[] message) => Sent.Add((to, message));
        public void Arrive(string id) => Joined(id, id.ToUpperInvariant());
        public void Go(string id) => Left(id);
        public void From(string id, params byte[] data) => Deliver(id, data);
        public override void Dispose()
        {
        }
    }

    [Fact]
    public void Each_members_messages_wait_in_their_own_queue()
    {
        var room = new TestRoom();
        room.Arrive("kai");
        room.Arrive("rae");
        room.From("kai", 1);
        room.From("rae", 2);
        room.From("kai", 3);

        var kai = new PeerLink(room, "kai");
        Assert.True(kai.TryReceive(out var a));
        Assert.True(kai.TryReceive(out var b));
        Assert.False(kai.TryReceive(out _));
        Assert.Equal(new byte[] { 1, 3 }, a.Concat(b));
        Assert.True(room.TryReceive("rae", out var c));
        Assert.Equal(new byte[] { 2 }, c);
        Assert.Equal("KAI", kai.PeerName);
    }

    [Fact]
    public void Someone_leaving_takes_their_messages_with_them()
    {
        var room = new TestRoom();
        room.Arrive("kai");
        var kai = new PeerLink(room, "kai");
        Assert.True(kai.PeerPresent);
        room.From("kai", 9);
        room.Go("kai");
        Assert.False(kai.PeerPresent);
        Assert.False(kai.TryReceive(out _));
        room.From("kai", 10); // a straggler after they've gone
        Assert.False(kai.TryReceive(out _));
    }

    [Fact]
    public void Broadcasting_sends_to_everyone_else()
    {
        var room = new TestRoom();
        room.Arrive("kai");
        room.Arrive("rae");
        room.Broadcast(new byte[] { 4 });
        Assert.Equal(new[] { "kai", "rae" }, room.Sent.Select(s => s.To));
    }
}
