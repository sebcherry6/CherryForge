using CherryForge.Core.Fight;
using CherryForge.Net;
using static CherryForge.Core.Tests.TestFights;

namespace CherryForge.Core.Tests;

// Live Fire's rollback netcode: two whole fights run side by side over a pretend network with lag and
// lost messages, and they have to come out exactly the same as each other - and the same as one fight
// run on one machine with both players' inputs.
public class LiveFireTests
{
    private const int Frames = 900;

    // what each player presses on each frame: mashing, walking about, the odd special
    private static InputButtons Press(int player, int frame)
    {
        var rng = new Random(player * 100_003 + frame / 6);
        var directions = new[] { InputButtons.None, InputButtons.Left, InputButtons.Right, InputButtons.Down,
            InputButtons.Down | InputButtons.Right, InputButtons.Up };
        var buttons = new[] { InputButtons.None, InputButtons.None, InputButtons.X, InputButtons.A, InputButtons.Z, InputButtons.C };
        return directions[rng.Next(directions.Length)] | (frame % 6 < 2 ? buttons[rng.Next(buttons.Length)] : InputButtons.None);
    }

    // the same fight on one machine, with the inputs each side actually used (theirs start InputDelay late)
    private static uint[] Reference(int frames)
    {
        var match = NewMatch(Load("temper"), Load("grind"));
        var checksums = new uint[frames];
        for (int f = 0; f < frames; f++)
        {
            var p1 = f < RollbackSession.InputDelay ? InputButtons.None : Press(1, f);
            var p2 = f < RollbackSession.InputDelay ? InputButtons.None : Press(2, f);
            match.Tick(new FighterInput(p1), new FighterInput(p2));
            checksums[f] = match.Checksum();
        }
        return checksums;
    }

    private static (RollbackSession One, RollbackSession Two) Pair(LoopbackNetwork network)
    {
        var one = new RollbackSession(NewMatch(Load("temper"), Load("grind")), network.A, localPlayer: 1);
        var two = new RollbackSession(NewMatch(Load("temper"), Load("grind")), network.B, localPlayer: 2);
        return (one, two);
    }

    // runs both until each has finished `frames` frames for certain, checking every final frame against the
    // single-machine fight as it goes
    private static void Play(LoopbackNetwork network, RollbackSession one, RollbackSession two, int frames, uint[] reference)
    {
        int checkedOne = -1, checkedTwo = -1;
        for (int tick = 0; tick < frames * 4 && (one.FinalFrame < frames - 1 || two.FinalFrame < frames - 1); tick++)
        {
            if (one.Frame < frames + 20)
                one.Advance(Press(1, one.Frame + RollbackSession.InputDelay));
            if (two.Frame < frames + 20)
                two.Advance(Press(2, two.Frame + RollbackSession.InputDelay));
            network.Step();

            checkedOne = CheckUpTo(one, checkedOne, frames, reference);
            checkedTwo = CheckUpTo(two, checkedTwo, frames, reference);
        }
        Assert.True(checkedOne >= frames - 1, $"side one only finished {checkedOne} frames");
        Assert.True(checkedTwo >= frames - 1, $"side two only finished {checkedTwo} frames");
    }

    private static int CheckUpTo(RollbackSession session, int done, int frames, uint[] reference)
    {
        for (int f = done + 1; f <= Math.Min(session.FinalFrame, frames - 1); f++)
        {
            var checksum = session.ChecksumAfter(f);
            Assert.NotNull(checksum);
            Assert.True(reference[f] == checksum, $"player {session.LocalPlayer} went wrong at frame {f}");
            done = f;
        }
        return done;
    }

    [Fact]
    public void With_no_lag_both_sides_play_the_same_fight()
    {
        var network = new LoopbackNetwork();
        var (one, two) = Pair(network);
        Play(network, one, two, Frames, Reference(Frames));
        Assert.False(one.Desynced || two.Desynced);
    }

    [Theory]
    [InlineData(3, 0, 0.0)]
    [InlineData(6, 3, 0.1)]
    [InlineData(4, 2, 0.3)]
    public void With_lag_and_lost_messages_rolling_back_still_gets_the_same_fight(int latency, int jitter, double loss)
    {
        var network = new LoopbackNetwork(latency, jitter, loss, seed: latency * 7 + jitter);
        var (one, two) = Pair(network);
        Play(network, one, two, Frames, Reference(Frames));

        // it really did have to guess and correct itself
        Assert.True(one.RolledBackFrames > 0 && two.RolledBackFrames > 0);
        Assert.False(one.Desynced || two.Desynced);
    }

    [Fact]
    public void If_the_other_side_goes_quiet_it_waits_instead_of_guessing_forever()
    {
        var network = new LoopbackNetwork();
        var (one, _) = Pair(network);

        int ran = 0;
        for (int i = 0; i < 60; i++)
            if (one.Advance(InputButtons.None))
                ran++;

        // it runs ahead as far as it's allowed to guess, then stops
        Assert.Equal(RollbackSession.InputDelay + RollbackSession.MaxPrediction, ran);
        Assert.True(one.StalledTicks > 0);
    }

    [Fact]
    public void Two_fights_that_drift_apart_are_caught()
    {
        var network = new LoopbackNetwork(latency: 2);
        var (one, two) = Pair(network);

        for (int tick = 0; tick < 400; tick++)
        {
            // something goes wrong on one side only (for a while, so a rollback can't undo it)
            if (tick is >= 100 and < 200)
                two.Match.P2.SetLife(10);
            one.Advance(Press(1, one.Frame + 2));
            two.Advance(Press(2, two.Frame + 2));
            network.Step();
        }

        Assert.True(one.Desynced || two.Desynced);
    }

    [Fact]
    public void Inputs_and_checksums_survive_the_trip()
    {
        var inputs = new[] { InputButtons.Left | InputButtons.X, InputButtons.None, InputButtons.Forge | InputButtons.Down };
        Assert.True(Packets.ReadInputs(Packets.Inputs(1234, inputs, 1200), out int first, out var back, out int ack));
        Assert.Equal(1234, first);
        Assert.Equal(inputs, back);
        Assert.Equal(1200, ack);

        Assert.True(Packets.ReadChecksum(Packets.Checksum(60, 0xDEADBEEF), out int frame, out uint checksum));
        Assert.Equal(60, frame);
        Assert.Equal(0xDEADBEEF, checksum);

        var lobby = Packets.ReadLobby(Packets.Lobby(new LobbyMessage("pick") { Fighter = "kiln", Ready = true }));
        Assert.Equal("pick", lobby!.Kind);
        Assert.Equal("kiln", lobby.Fighter);
        Assert.True(lobby.Ready);
    }

    [Fact]
    public void Lobby_messages_dont_confuse_the_netcode()
    {
        var network = new LoopbackNetwork(latency: 1);
        var (one, two) = Pair(network);
        network.B.Send(Packets.Lobby(new LobbyMessage("hello") { Name = "late" }));
        for (int tick = 0; tick < 120; tick++)
        {
            one.Advance(InputButtons.None);
            two.Advance(InputButtons.None);
            network.Step();
        }
        Assert.True(one.FinalFrame > 100);
    }
}
