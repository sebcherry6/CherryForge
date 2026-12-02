using CherryForge.Core.Fight;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// Lifebars, timer, round wins, power bars and the big ROUND / FIGHT / K.O. banners,
// drawn on the 1280x720 canvas in the forge colours.
public sealed class HudRenderer
{
    private const float BarWidth = 480;
    private const float BarHeight = 22;
    private const float BarTop = 34;
    private const float CentreX = CherryForgeGame.CanvasWidth / 2f;

    private readonly Primitives _primitives;
    private readonly BitmapFont _small;
    private readonly BitmapFont _big;

    // what to say under "P1 WINS THE MATCH", and a title over the fight (story fights)
    public string MatchOverHint { get; set; } = "Press Enter to choose your fighters again";
    public string Title { get; set; } = "";

    // the light "recent damage" part of each bar catches up to the real life slowly
    private float _p1Trail = 1f;
    private float _p2Trail = 1f;

    public HudRenderer(Primitives primitives, BitmapFont small, BitmapFont big)
    {
        _primitives = primitives;
        _small = small;
        _big = big;
    }

    public void Draw(SpriteBatch batch, Match match, long tick)
    {
        DrawLifeBar(batch, match.P1, ref _p1Trail, leftSide: true, tick);
        DrawLifeBar(batch, match.P2, ref _p2Trail, leftSide: false, tick);
        DrawTimer(batch, match, tick);
        DrawRoundWins(batch, match);
        DrawPowerBar(batch, match.P1, leftSide: true, tick);
        DrawPowerBar(batch, match.P2, leftSide: false, tick);
        DrawBanner(batch, match);

        if (Title.Length > 0)
            _small.DrawCentred(batch, Title, new Vector2(CentreX, BarTop + BarHeight + 52), ForgeColours.Ember * 0.9f, 0.8f);
    }

    // bars drain from the outside in, towards the timer
    private void DrawLifeBar(SpriteBatch batch, Fighter fighter, ref float trail, bool leftSide, long tick)
    {
        float life = Math.Clamp(fighter.Life / (float)fighter.MaxLife, 0f, 1f);
        trail = life >= trail ? life : Math.Max(life, trail - 0.006f);

        float innerEdge = leftSide ? CentreX - 60 : CentreX + 60;
        float left = leftSide ? innerEdge - BarWidth : innerEdge;

        _primitives.Rect(batch, left - 3, BarTop - 3, BarWidth + 6, BarHeight + 6, ForgeColours.Obsidian * 0.92f);
        _primitives.Outline(batch, left - 3, BarTop - 3, BarWidth + 6, BarHeight + 6, ForgeColours.Steel * 0.25f);

        DrawFill(batch, left, trail, leftSide, ForgeColours.Steel * 0.85f);

        // overheated: the bar runs white-hot and flickers
        var fill = fighter.Overheated
            ? Color.Lerp(ForgeColours.Ember, ForgeColours.Heat, 0.5f + 0.5f * MathF.Sin(tick * 0.35f))
            : ForgeColours.Molten;
        DrawFill(batch, left, life, leftSide, fill);

        // thin highlight along the top of the bar
        DrawFill(batch, left, life, leftSide, Color.White * 0.18f, heightFraction: 0.3f);

        string label = $"P{fighter.PlayerNumber}  {fighter.Character.DisplayName.ToUpperInvariant()}";
        var labelPosition = new Vector2(leftSide ? left : left + BarWidth, BarTop + BarHeight + 8);
        if (leftSide)
            _small.Draw(batch, label, labelPosition, ForgeColours.Steel);
        else
            _small.DrawRightAligned(batch, label, labelPosition, ForgeColours.Steel);

        if (fighter.Overheated)
        {
            var hot = new Vector2(leftSide ? left + BarWidth : left, BarTop + BarHeight + 8);
            var colour = ForgeColours.Ember * (0.75f + 0.25f * MathF.Sin(tick * 0.35f));
            if (leftSide)
                _small.DrawRightAligned(batch, "OVERHEAT", hot, colour);
            else
                _small.Draw(batch, "OVERHEAT", hot, colour);
        }
    }

    private void DrawFill(SpriteBatch batch, float left, float fraction, bool fromRight, Color colour, float heightFraction = 1f)
    {
        float width = BarWidth * fraction;
        float x = fromRight ? left + BarWidth - width : left;
        _primitives.Rect(batch, x, BarTop, width, BarHeight * heightFraction, colour);
    }

    private void DrawTimer(SpriteBatch batch, Match match, long tick)
    {
        const float size = 76;
        float left = CentreX - size / 2;

        _primitives.Rect(batch, left, BarTop - 14, size, 62, ForgeColours.Obsidian * 0.95f);
        _primitives.Outline(batch, left, BarTop - 14, size, 62, ForgeColours.Molten, 2);

        // no clock in the Combat Lab
        if (match.Rules.Training)
        {
            _big.DrawCentred(batch, "--", new Vector2(CentreX, BarTop + 17), ForgeColours.Steel * 0.6f, 0.62f);
            return;
        }

        bool hurry = match.TimeLeft <= 10 && match.Phase == MatchPhase.Fighting && (tick / 15) % 2 == 0;
        _big.DrawCentred(batch, match.TimeLeft.ToString("00"), new Vector2(CentreX, BarTop + 17),
            hurry ? ForgeColours.Ember : ForgeColours.Steel, 0.62f);
    }

    // a little cherry for each round won
    private void DrawRoundWins(SpriteBatch batch, Match match)
    {
        for (int i = 0; i < match.Rules.RoundsToWin; i++)
        {
            var p1Dot = new Vector2(CentreX - 70 - i * 20, BarTop + BarHeight + 18);
            var p2Dot = new Vector2(CentreX + 70 + i * 20, BarTop + BarHeight + 18);
            DrawWinDot(batch, p1Dot, match.P1Wins > i);
            DrawWinDot(batch, p2Dot, match.P2Wins > i);
        }
    }

    private void DrawWinDot(SpriteBatch batch, Vector2 centre, bool won)
    {
        if (won)
        {
            _primitives.Dot(batch, centre, 14, ForgeColours.Molten * 0.5f, soft: true);
            _primitives.Dot(batch, centre, 7, ForgeColours.Molten);
        }
        else
        {
            _primitives.Dot(batch, centre, 7, ForgeColours.Steel * 0.18f);
        }
    }

    private void DrawPowerBar(SpriteBatch batch, Fighter fighter, bool leftSide, long tick)
    {
        const float width = 260;
        const float height = 10;
        const float top = 682;
        float left = leftSide ? 40 : CherryForgeGame.CanvasWidth - 40 - width;
        float fraction = fighter.MaxPower > 0 ? fighter.Power / (float)fighter.MaxPower : 0;

        _primitives.Rect(batch, left - 2, top - 2, width + 4, height + 4, ForgeColours.Obsidian * 0.92f);
        float filled = width * fraction;
        _primitives.Rect(batch, leftSide ? left : left + width - filled, top, filled, height, ForgeColours.Ember);

        // a divider between each bar
        for (int level = 1000; level < fighter.MaxPower; level += 1000)
        {
            float x = left + width * level / fighter.MaxPower;
            _primitives.Rect(batch, x, top, 1, height, ForgeColours.Obsidian);
        }

        // When the Forge button has something to fire, the meter burns and says what it is -
        // like an X-ray bar lighting up. Otherwise it just shows how many bars are full.
        var ready = fighter.ControlEnabled ? fighter.ReadyForgeMove : null;
        float pulse = 0.5f + 0.5f * MathF.Sin(tick * 0.2f);
        if (ready != null)
        {
            _primitives.Outline(batch, left - 4, top - 4, width + 8, height + 8, ForgeColours.Molten * (0.5f + 0.5f * pulse), 2);
            _primitives.Dot(batch, new Vector2(left + width / 2, top + height / 2), width * 0.55f, ForgeColours.Molten * (0.12f * pulse), soft: true);
        }

        string label = ready != null
            ? $"FORGE {fighter.Power / 1000}   {ready.CommandName.ToUpperInvariant()} READY"
            : $"FORGE {fighter.Power / 1000}";
        var colour = ready != null ? Color.Lerp(ForgeColours.Ember, ForgeColours.Heat, pulse) : ForgeColours.Steel * 0.8f;
        var labelPosition = new Vector2(leftSide ? left : left + width, top - 22);
        if (leftSide)
            _small.Draw(batch, label, labelPosition, colour, 0.8f);
        else
            _small.DrawRightAligned(batch, label, labelPosition, colour, 0.8f);
    }

    private void DrawBanner(SpriteBatch batch, Match match)
    {
        string? text = match.Phase switch
        {
            MatchPhase.RoundCall => IsFinalRound(match) ? "FINAL ROUND" : $"ROUND {match.RoundNumber}",
            MatchPhase.FightCall => "FIGHT!",
            MatchPhase.RoundOver when match.PhaseTime < 90 => match.RoundEndedOnTime ? "TIME OVER" : "K.O.",
            MatchPhase.RoundOver => match.RoundWasDraw ? "DRAW" : $"P{match.RoundWinner?.PlayerNumber} WINS",
            MatchPhase.MatchOver => match.MatchWinner == null ? "DRAW GAME" : $"P{match.MatchWinner.PlayerNumber} WINS THE MATCH",
            MatchPhase.Meltdown when match.StrikeWhileHot => "STRIKE WHILE IT'S HOT",
            MatchPhase.Meltdown when match.FinishEffect is { Length: > 0 } && match.TicksSinceFinish > 50 => "MELTDOWN",
            _ => null
        };

        if (text == null)
            return;

        // pops in slightly bigger, then settles
        float scale = 1f + Math.Max(0, 8 - match.PhaseTime) * 0.05f;
        if (match.Phase == MatchPhase.MatchOver)
            scale *= 0.85f;
        if (text.Length > 14)
            scale *= 0.7f;
        if (match.Phase == MatchPhase.Meltdown && match.FinishEffect != null)
            scale = 1f + Math.Max(0, 58 - match.TicksSinceFinish) * 0.05f;

        var centre = new Vector2(CentreX, 300);
        var size = _big.Measure(text, scale);

        _primitives.Rect(batch, 0, centre.Y - size.Y / 2 - 12, CherryForgeGame.CanvasWidth, size.Y + 24, ForgeColours.Obsidian * 0.55f);
        _big.DrawCentred(batch, text, centre + new Vector2(4, 4), ForgeColours.Molten, scale);
        _big.DrawCentred(batch, text, centre, ForgeColours.Steel, scale);

        // the Meltdown window counts down under the words, burning away from both ends
        if (match.StrikeWhileHot)
        {
            float left = match.MeltdownTimeLeft / (float)Match.MeltdownWindow;
            float barWidth = 420 * left;
            _primitives.Rect(batch, CentreX - barWidth / 2, centre.Y + size.Y / 2 + 18, barWidth, 6, ForgeColours.Molten);
        }

        if (match.Phase == MatchPhase.MatchOver && match.PhaseTime > 60)
            _small.DrawCentred(batch, MatchOverHint, centre + new Vector2(0, size.Y / 2 + 34), ForgeColours.Steel * 0.75f);
    }

    private static bool IsFinalRound(Match match) =>
        match.P1Wins == match.Rules.RoundsToWin - 1 && match.P2Wins == match.Rules.RoundsToWin - 1;
}
