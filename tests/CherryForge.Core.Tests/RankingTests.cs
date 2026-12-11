using CherryForge.Net;

namespace CherryForge.Core.Tests;

// Ratings and Quick Match: what both players work out after a ranked duel, and how Quick Match finds a fight
public class RankingTests
{
    [Fact]
    public void Two_even_players_trade_sixteen_points()
    {
        Assert.Equal(1016, Rating.After(1000, 1000, won: true));
        Assert.Equal(984, Rating.After(1000, 1000, won: false));
    }

    [Fact]
    public void Beating_someone_better_is_worth_more_than_beating_someone_worse()
    {
        int upset = Rating.After(1000, 1400, won: true) - 1000;
        int expected = Rating.After(1400, 1000, won: true) - 1400;
        Assert.True(upset > expected, $"{upset} vs {expected}");
    }

    [Theory]
    [InlineData(1000, 1000)]
    [InlineData(1200, 900)]
    [InlineData(850, 1600)]
    public void What_one_player_gains_the_other_loses(int a, int b)
    {
        int gain = Rating.After(a, b, won: true) - a;
        int loss = Rating.After(b, a, won: false) - b;
        Assert.InRange(gain + loss, -1, 1); // rounding
    }

    [Fact]
    public void A_rating_never_drops_below_the_floor_and_a_missing_one_counts_as_new()
    {
        Assert.Equal(Rating.Lowest, Rating.After(Rating.Lowest, 2000, won: false));
        Assert.Equal(Rating.After(Rating.Start, Rating.Start, won: true), Rating.After(0, 0, won: true));
    }

    // a network with whatever rooms the test says
    private sealed class FakeRooms(params RoomInfo[] rooms) : IRoomService
    {
        public readonly List<string> Tried = new();
        public RoomOptions? Hosted;
        public HashSet<string> Full = new();
        public string Name => "fake";
        public void Update() { }
        public Task<IReadOnlyList<RoomInfo>> ListAsync(CancellationToken token) => Task.FromResult<IReadOnlyList<RoomInfo>>(rooms);

        public Task<RoomConnection> JoinAsync(string code, string name, CancellationToken token)
        {
            Tried.Add(code);
            if (Full.Contains(code))
                throw new RoomException("That room's full");
            return Task.FromResult(new RoomConnection(code, null!, RoomOptions.RankedDuel()));
        }

        public Task<RoomConnection> HostAsync(string name, RoomOptions options, CancellationToken token)
        {
            Hosted = options;
            return Task.FromResult(new RoomConnection("MINE", null!, options));
        }

        public void Dispose() { }
    }

    [Fact]
    public async Task Quick_match_joins_an_open_ranked_duel()
    {
        var rooms = new FakeRooms(
            new RoomInfo("AAAA", "Cup", 3, 8, Tournament: true),
            new RoomInfo("BBBB", "Friendly", 1, 2, Tournament: false, Ranked: false),
            new RoomInfo("CCCC", "Seb", 1, 2, Tournament: false, Ranked: true));
        var found = await QuickMatch.FindAsync(rooms, "Kai", CancellationToken.None);
        Assert.Equal("CCCC", found.Code);
        Assert.Equal(new[] { "CCCC" }, rooms.Tried);
    }

    [Fact]
    public async Task Quick_match_moves_on_when_a_room_fills_up_and_hosts_if_theres_nothing()
    {
        var rooms = new FakeRooms(new RoomInfo("CCCC", "Seb", 1, 2, false, Ranked: true)) { Full = { "CCCC" } };
        var found = await QuickMatch.FindAsync(rooms, "Kai", CancellationToken.None);
        Assert.Equal("MINE", found.Code);
        Assert.True(rooms.Hosted is { Ranked: true, Public: true, MaxPlayers: 2, Tournament: false });
    }

    [Fact]
    public void Of_two_players_waiting_alone_only_the_later_code_moves()
    {
        var waiting = new[] { new RoomInfo("KQRS", "A", 1, 2, false, Ranked: true), new RoomInfo("MNPQ", "B", 1, 2, false, Ranked: true) };
        Assert.Null(QuickMatch.ShouldMove(waiting, "KQRS"));
        Assert.Equal("KQRS", QuickMatch.ShouldMove(waiting, "MNPQ")?.Code);
        // a full one, or an unranked one, isn't somewhere to go
        Assert.Null(QuickMatch.ShouldMove(new[] { new RoomInfo("AAAA", "C", 2, 2, false, Ranked: true), new RoomInfo("BBBB", "D", 1, 2, false) }, "ZZZZ"));
    }
}
