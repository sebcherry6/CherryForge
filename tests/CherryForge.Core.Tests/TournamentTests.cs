using CherryForge.Net;

namespace CherryForge.Core.Tests;

// Tournament brackets: built from any number of players from 2 to 8, byes for the top seeds, and played
// all the way out - in double elimination nobody's out until they've lost twice.
public class TournamentTests
{
    private static List<string> Players(int count) => Enumerable.Range(1, count).Select(i => $"p{i}").ToList();

    // plays every fight, the winner picked at random (but the same every run)
    private static Bracket PlayOut(Bracket bracket, int seed)
    {
        var rng = new Random(seed);
        for (int guard = 0; guard < 100 && bracket.Next() is { } match; guard++)
            Assert.True(bracket.Report(match.Id, rng.Next(2) == 0 ? match.P1! : match.P2!));
        return bracket;
    }

    private static int Losses(Bracket bracket, string player) =>
        bracket.Matches.Count(m => m.Done && m.Loser == player && m.Winner != Bracket.Bye);

    [Fact]
    public void Two_players_just_fight_once()
    {
        var bracket = Bracket.Create(Players(2), BracketFormat.DoubleElimination);
        var match = Assert.IsType<BracketMatch>(bracket.Next());
        Assert.True(bracket.Report(match.Id, "p2"));
        Assert.Equal("p2", bracket.Champion);
        Assert.Null(bracket.Next());
    }

    [Fact]
    public void Four_players_double_elimination_has_winners_losers_and_a_grand_final()
    {
        var bracket = Bracket.Create(Players(4), BracketFormat.DoubleElimination);
        Assert.Equal(3, bracket.Matches.Count(m => !m.Losers && m.Round.StartsWith("WINNERS")));
        Assert.Equal(2, bracket.Matches.Count(m => m.Losers));
        Assert.Single(bracket.Matches, m => m.Round == "GRAND FINAL");
    }

    [Fact]
    public void The_top_seeds_only_meet_in_the_final()
    {
        var bracket = Bracket.Create(Players(8), BracketFormat.SingleElimination);
        var first = bracket.Matches.Where(m => m.P1 != null && m.P2 != null).ToList();
        Assert.Equal(4, first.Count);
        Assert.Contains(first, m => m.P1 == "p1" && m.P2 == "p8");
        // p1 and p2 are in different halves
        int half(string p) => first.FindIndex(m => m.P1 == p || m.P2 == p) / 2;
        Assert.NotEqual(half("p1"), half("p2"));
    }

    [Fact]
    public void With_odd_numbers_the_top_seeds_get_byes()
    {
        var bracket = Bracket.Create(Players(3), BracketFormat.SingleElimination);
        var next = Assert.IsType<BracketMatch>(bracket.Next());
        Assert.DoesNotContain("p1", new[] { next.P1, next.P2 });
        // p1 is already waiting in the final
        Assert.Contains(bracket.Matches, m => m.Round == "FINAL" && m.P1 == "p1");
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void Double_elimination_plays_out_and_everyone_but_the_champion_loses_twice(int players)
    {
        for (int seed = 0; seed < 20; seed++)
        {
            var bracket = PlayOut(Bracket.Create(Players(players), BracketFormat.DoubleElimination), seed);
            var champion = Assert.IsType<string>(bracket.Champion);
            Assert.True(Losses(bracket, champion) <= 1);
            foreach (var player in Players(players).Where(p => p != champion))
                Assert.Equal(players == 2 ? 1 : 2, Losses(bracket, player));
            Assert.Equal(players, bracket.Standings().Count);
        }
    }

    [Theory]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(8)]
    public void Single_elimination_plays_out_and_one_loss_is_the_end(int players)
    {
        for (int seed = 0; seed < 20; seed++)
        {
            var bracket = PlayOut(Bracket.Create(Players(players), BracketFormat.SingleElimination), seed);
            var champion = Assert.IsType<string>(bracket.Champion);
            Assert.Equal(0, Losses(bracket, champion));
            foreach (var player in Players(players).Where(p => p != champion))
                Assert.Equal(1, Losses(bracket, player));
        }
    }

    [Fact]
    public void Coming_from_the_losers_side_and_winning_the_grand_final_forces_a_reset()
    {
        var bracket = Bracket.Create(Players(4), BracketFormat.DoubleElimination);
        // the winners' side goes to seed order, the losers' side too
        while (bracket.Next() is { } match && match.Round != "GRAND FINAL")
            bracket.Report(match.Id, match.P1!);
        var final = Assert.IsType<BracketMatch>(bracket.Next());
        Assert.Equal("GRAND FINAL", final.Round);

        Assert.True(bracket.Report(final.Id, final.P2!));
        Assert.Null(bracket.Champion);
        var reset = Assert.IsType<BracketMatch>(bracket.Next());
        Assert.Equal("GRAND FINAL RESET", reset.Round);

        Assert.True(bracket.Report(reset.Id, reset.P2!));
        Assert.Equal(final.P2, bracket.Champion);
    }

    [Fact]
    public void A_result_for_the_wrong_match_or_a_player_not_in_it_is_ignored()
    {
        var bracket = Bracket.Create(Players(4), BracketFormat.SingleElimination);
        var match = bracket.Next()!;
        Assert.False(bracket.Report(match.Id, "nobody"));
        Assert.False(bracket.Report(99, match.P1!));
        Assert.True(bracket.Report(match.Id, match.P1!));
        Assert.False(bracket.Report(match.Id, match.P2!)); // already decided
    }

    [Fact]
    public void Someone_leaving_hands_their_fights_to_their_opponents()
    {
        var bracket = Bracket.Create(Players(4), BracketFormat.DoubleElimination);
        var first = bracket.Next()!;
        string leaver = first.P2!;
        bracket.Forfeit(leaver);

        Assert.Equal(first.P1, first.Winner);
        PlayOut(bracket, 3);
        Assert.NotNull(bracket.Champion);
        Assert.NotEqual(leaver, bracket.Champion);
    }

    [Fact]
    public void Everyone_but_one_leaving_makes_them_the_champion()
    {
        var bracket = Bracket.Create(Players(3), BracketFormat.DoubleElimination);
        bracket.Forfeit("p2");
        bracket.Forfeit("p3");
        Assert.Equal("p1", bracket.Champion);
    }

    [Fact]
    public void Every_screen_rebuilds_the_same_bracket_from_the_hosts_record()
    {
        var record = new BracketRecord { Format = BracketFormat.DoubleElimination, Players = Players(6) };
        var host = record.Build();
        var rng = new Random(5);
        for (int i = 0; i < 4 && host.Next() is { } match; i++)
            Assert.True(record.Won(host, match.Id, rng.Next(2) == 0 ? match.P1! : match.P2!));
        record.Forfeited(host, "p4");

        var copy = new BracketRecord
        {
            Format = record.Format,
            Players = record.Players.ToList(),
            Steps = BracketRecord.ReadSteps(record.StepsText)
        }.Build();
        Assert.Equal(host.Matches.Select(m => (m.Id, m.P1, m.P2, m.Winner)), copy.Matches.Select(m => (m.Id, m.P1, m.P2, m.Winner)));
        Assert.Equal(host.Next()?.Id, copy.Next()?.Id);
    }

    [Fact]
    public void A_full_tournament_room_message_fits_in_one_packet()
    {
        // eight Epic-length ids and a finished double-elimination bracket
        var ids = Enumerable.Range(0, 8).Select(i => Guid.NewGuid().ToString("N")).ToList();
        var record = new BracketRecord { Format = BracketFormat.DoubleElimination, Players = ids };
        var bracket = record.Build();
        while (bracket.Next() is { } match)
            record.Won(bracket, match.Id, match.P2!);
        var message = Packets.Lobby(new LobbyMessage("room")
        {
            Tournament = true,
            Format = (int)record.Format,
            Phase = 2,
            Players = record.Players,
            Steps = record.StepsText
        });
        Assert.True(message.Length < 1170, $"{message.Length} bytes");
    }
}
