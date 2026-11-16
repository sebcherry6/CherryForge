using CherryForge.Branding;
using CherryForge.Core.Fight;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// Lifebars, timer, round wins, power bars and the big ROUND / FIGHT / K.O. banners,
// drawn on the 960x720 canvas in WebCherry colours.
public sealed class HudRenderer
{
    private const float BarWidth = 380;
    private const float BarHeight = 22;
    private const float BarTop = 34;
    private const float CentreX = CherryForgeGame.CanvasWidth / 2f;

    private readonly Primitives _primitives;
    private readonly BitmapFont _small;
    private readonly BitmapFont _big;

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
        DrawPowerBar(batch, match.P1, leftSide: true);
        DrawPowerBar(batch, match.P2, leftSide: false);
        DrawBanner(batch, match);
    }

    // bars drain from the outside in, towards the timer
    private void DrawLifeBar(SpriteBatch batch, Fighter fighter, ref float trail, bool leftSide, long tick)
    {
        float life = Math.Clamp(fighter.Life / (float)fighter.MaxLife, 0f, 1f);
        trail = life >= trail ? life : Math.Max(life, trail - 0.006f);

        float innerEdge = leftSide ? CentreX - 60 : CentreX + 60;
        float left = leftSide ? innerEdge - BarWidth : innerEdge;

        _primitives.Rect(batch, left - 3, BarTop - 3, BarWidth + 6, BarHeight + 6, BrandColours.Background * 0.92f);
        _primitives.Outline(batch, left - 3, BarTop - 3, BarWidth + 6, BarHeight + 6, BrandColours.Text * 0.25f);

        DrawFill(batch, left, trail, leftSide, BrandColours.Text * 0.85f);

        // low life pulses between the two accent colours
        var fill = life < 0.25f && (tick / 8) % 2 == 0 ? BrandColours.SecondaryAccent : BrandColours.PrimaryAccent;
        DrawFill(batch, left, life, leftSide, fill);

        // thin highlight along the top of the bar
        DrawFill(batch, left, life, leftSide, Color.White * 0.18f, heightFraction: 0.3f);

        string label = $"P{fighter.PlayerNumber}  {fighter.Character.DisplayName.ToUpperInvariant()}";
        var labelPosition = new Vector2(leftSide ? left : left + BarWidth, BarTop + BarHeight + 8);
        if (leftSide)
            _small.Draw(batch, label, labelPosition, BrandColours.Text);
        else
            _small.DrawRightAligned(batch, label, labelPosition, BrandColours.Text);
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

        _primitives.Rect(batch, left, BarTop - 14, size, 62, BrandColours.Background * 0.95f);
        _primitives.Outline(batch, left, BarTop - 14, size, 62, BrandColours.PrimaryAccent, 2);

        bool hurry = match.TimeLeft <= 10 && match.Phase == MatchPhase.Fighting && (tick / 15) % 2 == 0;
        _big.DrawCentred(batch, match.TimeLeft.ToString("00"), new Vector2(CentreX, BarTop + 17),
            hurry ? BrandColours.SecondaryAccent : BrandColours.Text, 0.62f);
    }

    // a little cherry for each round won
    private void DrawRoundWins(SpriteBatch batch, Match match)
    {
        for (int i = 0; i < Match.RoundsToWin; i++)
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
            _primitives.Dot(batch, centre, 14, BrandColours.PrimaryAccent * 0.5f, soft: true);
            _primitives.Dot(batch, centre, 7, BrandColours.PrimaryAccent);
        }
        else
        {
            _primitives.Dot(batch, centre, 7, BrandColours.Text * 0.18f);
        }
    }

    private void DrawPowerBar(SpriteBatch batch, Fighter fighter, bool leftSide)
    {
        const float width = 260;
        const float height = 10;
        const float top = 682;
        float left = leftSide ? 40 : CherryForgeGame.CanvasWidth - 40 - width;
        float fraction = fighter.MaxPower > 0 ? fighter.Power / (float)fighter.MaxPower : 0;

        _primitives.Rect(batch, left - 2, top - 2, width + 4, height + 4, BrandColours.Background * 0.92f);
        float filled = width * fraction;
        _primitives.Rect(batch, leftSide ? left : left + width - filled, top, filled, height, BrandColours.SecondaryAccent);

        // a divider between each bar
        for (int level = 1000; level < fighter.MaxPower; level += 1000)
        {
            float x = left + width * level / fighter.MaxPower;
            _primitives.Rect(batch, x, top, 1, height, BrandColours.Background);
        }

        // the Forge Meter: three bars of 1000, one per level
        string label = $"FORGE {fighter.Power / 1000}";
        var labelPosition = new Vector2(leftSide ? left : left + width, top - 22);
        if (leftSide)
            _small.Draw(batch, label, labelPosition, BrandColours.Text * 0.8f, 0.8f);
        else
            _small.DrawRightAligned(batch, label, labelPosition, BrandColours.Text * 0.8f, 0.8f);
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
            _ => null
        };

        if (text == null)
            return;

        // pops in slightly bigger, then settles
        float scale = 1f + Math.Max(0, 8 - match.PhaseTime) * 0.05f;
        if (match.Phase == MatchPhase.MatchOver)
            scale *= 0.85f;

        var centre = new Vector2(CentreX, 300);
        var size = _big.Measure(text, scale);

        _primitives.Rect(batch, 0, centre.Y - size.Y / 2 - 12, CherryForgeGame.CanvasWidth, size.Y + 24, BrandColours.Background * 0.55f);
        _big.DrawCentred(batch, text, centre + new Vector2(4, 4), BrandColours.PrimaryAccent, scale);
        _big.DrawCentred(batch, text, centre, BrandColours.Text, scale);

        if (match.Phase == MatchPhase.MatchOver && match.PhaseTime > 60)
            _small.DrawCentred(batch, "Press Enter to choose another arena", centre + new Vector2(0, size.Y / 2 + 34), BrandColours.Text * 0.75f);
    }

    private static bool IsFinalRound(Match match) =>
        match.P1Wins == Match.RoundsToWin - 1 && match.P2Wins == Match.RoundsToWin - 1;
}
