namespace CherryForge.Net;

// Your online record: wins and losses from every online fight, and a rating that only ranked duels move
public sealed record PlayerRecord(int Wins, int Losses, int Rating);

public sealed record LeaderboardEntry(int Rank, string Name, int Rating, bool Me);

// What a network keeps about players between sessions - records and the leaderboard. Epic does this with
// its Stats and Leaderboards services; the room server doesn't, so its players only have the record kept
// on their own PC.
public interface IRankings
{
    // the signed-in player's record as the network has it, or null if it has nothing yet
    Task<PlayerRecord?> MineAsync(string name, CancellationToken token);

    // the top of the rating leaderboard
    Task<IReadOnlyList<LeaderboardEntry>> TopAsync(string name, CancellationToken token);

    // after a fight: one more win or loss, and the new rating if a ranked duel changed it. Fire and forget.
    void Record(bool won, int? rating);
}

// Elo, the chess rating: beat someone rated above you and you gain more than for beating someone below.
// Both sides work out the same numbers from the two ratings before the fight.
public static class Rating
{
    public const int Start = 1000;
    public const int Lowest = 100;
    private const int K = 32;

    // the chance a player rated `mine` beats one rated `theirs`
    public static double Expected(int mine, int theirs) => 1.0 / (1.0 + Math.Pow(10, (theirs - mine) / 400.0));

    public static int After(int mine, int theirs, bool won)
    {
        if (mine <= 0)
            mine = Start;
        if (theirs <= 0)
            theirs = Start;
        int change = (int)Math.Round(K * ((won ? 1 : 0) - Expected(mine, theirs)));
        return Math.Max(Lowest, mine + change);
    }
}

// Quick Match: join an open ranked duel if there is one, otherwise make one and wait for someone. When two
// players both end up waiting in rooms of their own, the one with the later code moves to the other's
// (ShouldMove), so they always find each other.
public static class QuickMatch
{
    public static bool IsOpen(RoomInfo room) => room.Ranked && !room.Tournament && room.Players < room.MaxPlayers;

    public static async Task<RoomConnection> FindAsync(IRoomService service, string name, CancellationToken token)
    {
        var rooms = await service.ListAsync(token).ConfigureAwait(false);
        foreach (var room in rooms.Where(IsOpen))
        {
            try
            {
                return await service.JoinAsync(room.Code, name, token).ConfigureAwait(false);
            }
            catch (RoomException)
            {
                // just filled up, or closed - try the next
            }
        }
        return await service.HostAsync(name, RoomOptions.RankedDuel(), token).ConfigureAwait(false);
    }

    // waiting alone in our own quick-match room: is there someone else waiting we should go to instead?
    public static RoomInfo? ShouldMove(IEnumerable<RoomInfo> rooms, string myCode) =>
        rooms.Where(r => IsOpen(r) && r.Players == 1 && string.CompareOrdinal(r.Code, myCode) < 0)
            .OrderBy(r => r.Code, StringComparer.Ordinal)
            .FirstOrDefault();
}
