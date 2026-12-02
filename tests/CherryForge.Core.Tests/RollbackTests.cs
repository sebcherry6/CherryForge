using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Tests;

// What rollback netcode relies on: the same inputs always give the same fight,
// and restoring a snapshot then replaying gives exactly the same result as never having rolled back.
public class RollbackTests
{


    [Fact]
    public void Two_matches_given_the_same_inputs_stay_identical()
    {
        var a = NewMatch();
        var b = NewMatch();
        var inputs = RecordCpuInputs(ticks: 3000, seed: 7);

        for (int tick = 0; tick < inputs.Count; tick++)
        {
            a.Tick(inputs[tick].P1, inputs[tick].P2);
            b.Tick(inputs[tick].P1, inputs[tick].P2);
            Assert.Equal(a.Checksum(), b.Checksum());
        }
    }

    [Fact]
    public void Restoring_a_snapshot_and_replaying_gives_the_same_fight()
    {
        var inputs = RecordCpuInputs(ticks: 2400, seed: 3);
        var match = NewMatch();

        // play to the middle of the fight and remember that moment
        for (int tick = 0; tick < 1200; tick++)
            match.Tick(inputs[tick].P1, inputs[tick].P2);
        var saved = match.Save();
        uint savedChecksum = match.Checksum();

        // play on to the end
        for (int tick = 1200; tick < inputs.Count; tick++)
            match.Tick(inputs[tick].P1, inputs[tick].P2);
        uint firstRun = match.Checksum();

        // jump back and replay the same inputs - must land on the same result
        match.Restore(saved);
        Assert.Equal(savedChecksum, match.Checksum());

        for (int tick = 1200; tick < inputs.Count; tick++)
            match.Tick(inputs[tick].P1, inputs[tick].P2);

        Assert.Equal(firstRun, match.Checksum());
    }

    [Fact]
    public void Rolling_back_to_correct_a_late_input_matches_a_game_that_had_it_on_time()
    {
        var inputs = RecordCpuInputs(ticks: 1500, seed: 11);

        // the "real" game: P2's input on tick 1000 is a jab
        var actual = inputs.ToList();
        actual[1000] = (actual[1000].P1, new FighterInput(InputButtons.X));
        var reference = NewMatch();
        foreach (var (p1, p2) in actual)
            reference.Tick(p1, p2);

        // the networked game: predicted the old input for tick 1000, then found out 8 ticks later
        var match = NewMatch();
        MatchSnapshot? beforeLateInput = null;
        for (int tick = 0; tick < inputs.Count; tick++)
        {
            if (tick == 1000)
                beforeLateInput = match.Save();
            match.Tick(inputs[tick].P1, inputs[tick].P2);

            if (tick == 1008)
            {
                // the real input arrives: rewind to tick 1000 and replay with it
                match.Restore(beforeLateInput!);
                for (int replay = 1000; replay <= 1008; replay++)
                    match.Tick(actual[replay].P1, actual[replay].P2);
            }
        }

        Assert.Equal(reference.Checksum(), match.Checksum());
    }

    // Temper against Grind: between them they use most of the engine (buffs, counters, wall bounces)
    private static Match NewMatch() =>
        new(new StageDefinition(), new Fighter(TestContent.Temper.Value, 1, 1), new Fighter(TestContent.Grind.Value, 2, 1));

    // plays a CPU-vs-CPU match once and keeps the inputs, so tests can replay them exactly
    private static List<(FighterInput P1, FighterInput P2)> RecordCpuInputs(int ticks, int seed)
    {
        var match = NewMatch();
        var cpu1 = new CpuController(seed) { BlockChance = 0.3f };
        var cpu2 = new CpuController(seed + 100) { BlockChance = 0.3f };
        var inputs = new List<(FighterInput, FighterInput)>();

        for (int i = 0; i < ticks; i++)
        {
            var p1 = cpu1.NextInput(match.P1, match.P2);
            var p2 = cpu2.NextInput(match.P2, match.P1);
            inputs.Add((p1, p2));
            match.Tick(p1, p2);
        }

        return inputs;
    }
}
