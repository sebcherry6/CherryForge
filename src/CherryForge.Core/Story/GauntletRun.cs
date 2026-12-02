using CherryForge.Core.Fight;

namespace CherryForge.Core.Story;

// Keeps track of a story fight while it's played: which opponent is up, and how much life the
// player carries into the next one. A single fight is just a gauntlet of one.
public sealed class GauntletRun
{
    private readonly FightStep _step;
    private int? _carriedLife;

    public GauntletRun(FightStep step) => _step = step;

    public int OpponentIndex { get; private set; }
    public string Opponent => _step.Opponents[OpponentIndex];
    public bool IsFinished => OpponentIndex >= _step.Opponents.Count;

    public MatchRules Rules => new()
    {
        RoundsToWin = Math.Max(1, _step.Rounds),
        P1StartLife = _carriedLife,
        PlayIntros = OpponentIndex == 0,  // only the first one - the rest just walk in
        AllowMeltdown = false
    };

    // the player beat the current opponent with this much life left (out of maxLife).
    // Returns true when that was the last one.
    public bool Won(int lifeLeft, int maxLife)
    {
        OpponentIndex++;
        _carriedLife = Math.Min(maxLife, lifeLeft + _step.TopUp);
        return IsFinished;
    }

    // lost - the whole gauntlet starts again from the first opponent at full life
    public void Restart()
    {
        OpponentIndex = 0;
        _carriedLife = null;
    }
}
