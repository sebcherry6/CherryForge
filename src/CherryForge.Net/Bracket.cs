namespace CherryForge.Net;

public enum BracketFormat
{
    DoubleElimination,
    SingleElimination
}

// One fight in a bracket. P1 and P2 are player ids (null = not decided yet, Bye = nobody's coming).
// WinnerTo/LoserTo say which match each goes on to, and as which side.
public sealed class BracketMatch
{
    public int Id { get; set; }
    public string Round { get; set; } = "";
    public bool Losers { get; set; }
    public string? P1 { get; set; }
    public string? P2 { get; set; }
    public string? Winner { get; set; }
    public int WinnerTo { get; set; } = -1;
    public int WinnerSide { get; set; }
    public int LoserTo { get; set; } = -1;
    public int LoserSide { get; set; }

    public bool Ready => P1 != null && P2 != null && Winner == null && P1 != Bracket.Bye && P2 != Bracket.Bye;
    public bool Done => Winner != null;
    public string? Loser => Winner == null ? null : Winner == P1 ? P2 : P1;
}

// A tournament bracket, run by the room's host. Players are seeded in the order given; with fewer
// players than the bracket's size, the top seeds get byes. Double elimination has a winners side, a
// losers side and a grand final - and if the player from the losers side wins that, a reset decides it.
//
// Plain data with public setters, so the host can send the whole thing to everyone as JSON after each
// result and every screen draws the same bracket.
public sealed class Bracket
{
    public const string Bye = "~bye";

    public BracketFormat Format { get; set; }
    public List<string> Players { get; set; } = new();
    public List<BracketMatch> Matches { get; set; } = new();
    public string? Champion { get; set; }
    public bool ResetPlayed { get; set; }

    public bool Finished => Champion != null;

    public static Bracket Create(IReadOnlyList<string> players, BracketFormat format)
    {
        if (players.Count < 2)
            throw new ArgumentException("A bracket needs at least two players", nameof(players));
        var bracket = new Bracket { Format = format, Players = players.ToList() };
        int size = 2;
        while (size < players.Count)
            size *= 2;
        var seeds = SeedOrder(size).Select(s => s < players.Count ? players[s] : Bye).ToList();
        if (format == BracketFormat.SingleElimination || size == 2)
            bracket.BuildSingle(seeds, size);
        else
            bracket.BuildDouble(seeds, size);
        bracket.Settle();
        return bracket;
    }

    // the next fight to play: the lowest-numbered one with both players known
    public BracketMatch? Next() => Matches.FirstOrDefault(m => m.Ready);

    public BracketMatch? Find(int id) => Matches.FirstOrDefault(m => m.Id == id);

    // a fight's result. False if it wasn't a fight waiting to be played, or the winner wasn't in it.
    public bool Report(int matchId, string winner)
    {
        var match = Find(matchId);
        if (match is not { Ready: true } || (winner != match.P1 && winner != match.P2))
            return false;
        Decide(match, winner);
        Settle();
        return true;
    }

    // someone's left: every fight they're in or due to be in goes to the other side
    public void Forfeit(string player)
    {
        foreach (var match in Matches.Where(m => !m.Done))
        {
            if (match.P1 == player)
                match.P1 = Bye;
            if (match.P2 == player)
                match.P2 = Bye;
        }
        if (Champion == null && Players.Remove(player))
            Settle();
    }

    // where a player finished: 1 for the champion, 2 for the runner-up, then by how late they went out
    public IReadOnlyList<string> Standings()
    {
        var order = new List<string>();
        if (Champion != null)
            order.Add(Champion);
        foreach (var match in Matches.Where(m => m.Done).OrderByDescending(m => m.Id))
        {
            var loser = match.Loser;
            if (loser != null && loser != Bye && !order.Contains(loser) && IsOut(loser, match))
                order.Add(loser);
        }
        foreach (var player in Players.Where(p => !order.Contains(p)))
            order.Add(player);
        return order;
    }

    // lost this match and never played again after it
    private bool IsOut(string player, BracketMatch lost) =>
        !Matches.Any(m => m.Id > lost.Id && (m.P1 == player || m.P2 == player));

    // ---- building ----------------------------------------------------------------------------------

    // standard seeding: 1 plays the lowest seed, and 1 and 2 can only meet in the final
    private static List<int> SeedOrder(int size)
    {
        var order = new List<int> { 0 };
        while (order.Count < size)
        {
            int count = order.Count * 2;
            order = order.SelectMany(s => new[] { s, count - 1 - s }).ToList();
        }
        return order;
    }

    private BracketMatch Add(string round, bool losers = false)
    {
        var match = new BracketMatch { Id = Matches.Count, Round = round, Losers = losers };
        Matches.Add(match);
        return match;
    }

    private static void Feed(BracketMatch from, BracketMatch to, int side, bool loser = false)
    {
        if (loser)
        {
            from.LoserTo = to.Id;
            from.LoserSide = side;
        }
        else
        {
            from.WinnerTo = to.Id;
            from.WinnerSide = side;
        }
    }

    private static string RoundName(int matchesInRound, string prefix) => matchesInRound switch
    {
        1 => prefix + "FINAL",
        2 => prefix + "SEMI-FINAL",
        4 => prefix + "QUARTER-FINAL",
        _ => prefix + "ROUND"
    };

    // the winners' side (all of single elimination): pairs of seeds, then winners pair off round by round
    private List<List<BracketMatch>> BuildWinners(List<string> seeds, int size, string prefix)
    {
        var rounds = new List<List<BracketMatch>>();
        var first = new List<BracketMatch>();
        for (int i = 0; i < size; i += 2)
        {
            var match = Add(RoundName(size / 2, prefix));
            match.P1 = seeds[i];
            match.P2 = seeds[i + 1];
            first.Add(match);
        }
        rounds.Add(first);
        while (rounds[^1].Count > 1)
        {
            var previous = rounds[^1];
            var next = new List<BracketMatch>();
            for (int i = 0; i < previous.Count; i += 2)
            {
                var match = Add(RoundName(previous.Count / 2, prefix));
                Feed(previous[i], match, 1);
                Feed(previous[i + 1], match, 2);
                next.Add(match);
            }
            rounds.Add(next);
        }
        return rounds;
    }

    private void BuildSingle(List<string> seeds, int size) => BuildWinners(seeds, size, "");

    private void BuildDouble(List<string> seeds, int size)
    {
        var winners = BuildWinners(seeds, size, "WINNERS ");

        // losers' side: round 1 pairs the losers of winners' round 1; then each "drop" round meets the
        // survivors with the players just knocked down from the winners' side, and (except at the end)
        // a round halves them again
        var losers = new List<BracketMatch>();
        var current = new List<BracketMatch>();
        var firstLosers = winners[0];
        for (int i = 0; i < firstLosers.Count; i += 2)
        {
            var match = Add("LOSERS ROUND 1", losers: true);
            Feed(firstLosers[i], match, 1, loser: true);
            Feed(firstLosers[i + 1], match, 2, loser: true);
            current.Add(match);
        }
        losers.AddRange(current);

        int round = 2;
        for (int w = 1; w < winners.Count; w++)
        {
            // knocked-down players come in the other way round, so nobody meets the same person straight away
            var dropping = winners[w].AsEnumerable().Reverse().ToList();
            var drop = new List<BracketMatch>();
            for (int i = 0; i < current.Count; i++)
            {
                var match = Add(w == winners.Count - 1 ? "LOSERS FINAL" : $"LOSERS ROUND {round}", losers: true);
                Feed(current[i], match, 1);
                Feed(dropping[i], match, 2, loser: true);
                drop.Add(match);
            }
            round++;
            current = drop;
            losers.AddRange(drop);

            if (current.Count > 1)
            {
                var halved = new List<BracketMatch>();
                for (int i = 0; i < current.Count; i += 2)
                {
                    var match = Add($"LOSERS ROUND {round}", losers: true);
                    Feed(current[i], match, 1);
                    Feed(current[i + 1], match, 2);
                    halved.Add(match);
                }
                round++;
                current = halved;
                losers.AddRange(halved);
            }
        }

        var final = Add("GRAND FINAL");
        Feed(winners[^1][0], final, 1);
        Feed(current[0], final, 2);
    }

    // ---- playing it out ----------------------------------------------------------------------------

    private void Decide(BracketMatch match, string winner)
    {
        match.Winner = winner;
        var loser = match.Loser!;

        if (match.Round == "GRAND FINAL" && Format == BracketFormat.DoubleElimination && !ResetPlayed && winner == match.P2)
        {
            // the player from the losers' side has beaten the unbeaten one: one more to decide it
            ResetPlayed = true;
            var reset = Add("GRAND FINAL RESET");
            reset.P1 = match.P1;
            reset.P2 = match.P2;
            return;
        }

        if (match.WinnerTo >= 0)
            Place(Matches[match.WinnerTo], match.WinnerSide, winner);
        else if (winner != Bye)
            Champion = winner;
        if (match.LoserTo >= 0)
            Place(Matches[match.LoserTo], match.LoserSide, loser);
    }

    private static void Place(BracketMatch match, int side, string player)
    {
        if (side == 1)
            match.P1 = player;
        else
            match.P2 = player;
    }

    // byes play themselves: anyone facing nobody goes straight through, and nobody facing nobody passes
    // nobody on
    private void Settle()
    {
        bool changed = true;
        while (changed && Champion == null)
        {
            changed = false;
            foreach (var match in Matches.Where(m => !m.Done && m.P1 != null && m.P2 != null))
            {
                if (match.P1 == Bye || match.P2 == Bye)
                {
                    string winner = match.P1 == Bye ? match.P2! : match.P1!;
                    // a grand final against nobody: the other player's the champion, no reset
                    if (match.Round.StartsWith("GRAND FINAL", StringComparison.Ordinal))
                    {
                        match.Winner = winner;
                        Champion = winner == Bye ? null : winner;
                        if (Champion != null)
                            break;
                        continue;
                    }
                    Decide(match, winner);
                    changed = true;
                    break;
                }
            }
        }

        // only one real player left anywhere: they've won
        if (Champion == null && Players.Count == 1)
            Champion = Players[0];
    }
}

// A bracket as the host sends it: the seeding, the format and every step since (results and forfeits), so
// it stays small and every screen rebuilds exactly the same bracket. Steps look like "w4.2" (match 4 won by
// player 2 of the seeding) and "f5" (player 5 forfeits).
public sealed class BracketRecord
{
    public BracketFormat Format { get; set; }
    public List<string> Players { get; set; } = new();
    public List<string> Steps { get; set; } = new();

    public Bracket Build()
    {
        var bracket = Bracket.Create(Players, Format);
        foreach (var step in Steps)
        {
            if (step.StartsWith('w') && step[1..].Split('.') is [var match, var player]
                && int.TryParse(match, out int id) && int.TryParse(player, out int p) && p >= 0 && p < Players.Count)
                bracket.Report(id, Players[p]);
            else if (step.StartsWith('f') && int.TryParse(step[1..], out int f) && f >= 0 && f < Players.Count)
                bracket.Forfeit(Players[f]);
        }
        return bracket;
    }

    public bool Won(Bracket bracket, int match, string winner)
    {
        int p = Players.IndexOf(winner);
        if (p < 0 || !bracket.Report(match, winner))
            return false;
        Steps.Add($"w{match}.{p}");
        return true;
    }

    public void Forfeited(Bracket bracket, string player)
    {
        int p = Players.IndexOf(player);
        if (p < 0 || Steps.Contains($"f{p}"))
            return;
        bracket.Forfeit(player);
        Steps.Add($"f{p}");
    }

    public string StepsText => string.Join(',', Steps);

    public static List<string> ReadSteps(string? text) =>
        string.IsNullOrEmpty(text) ? new List<string>() : text.Split(',').ToList();
}
