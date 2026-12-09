using CherryForge.Core.Fight;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// Lifebars, timer, round wins, power bars and the big ROUND / FIGHT / K.O. banners, drawn on the 1280x720
// canvas comic-book style: slanted panels with ink borders and hard shadows, starbursts behind the timer and
// the calls, extruded lettering. The shapes go in first (ComicUi draws them under the batch), then the words.
public sealed class HudRenderer
{
    private const float BarWidth = 480;
    private const float BarHeight = 22;
    private const float BarTop = 34;
    private const float Slant = 12;
    private const float CentreX = CherryForgeGame.CanvasWidth / 2f;

    private static readonly Color Paper = new(240, 230, 210);

    private readonly Primitives _primitives;
    private readonly BitmapFont _small;
    private readonly BitmapFont _big;
    private readonly ComicUi _comic;

    // what to say under "P1 WINS THE MATCH", and a title over the fight (story fights)
    public string MatchOverHint { get; set; } = "Press Enter to choose your fighters again";
    public string Title { get; set; } = "";

    // the light "recent damage" part of each bar catches up to the real life slowly
    private float _p1Trail = 1f;
    private float _p2Trail = 1f;

    public HudRenderer(Primitives primitives, BitmapFont small, BitmapFont big, ComicUi comic)
    {
        _primitives = primitives;
        _small = small;
        _big = big;
        _comic = comic;
    }

    // transform = the canvas transform the batch was begun with
    public void Draw(SpriteBatch batch, Match match, long tick, Matrix transform)
    {
        UpdateTrail(match.P1, ref _p1Trail);
        UpdateTrail(match.P2, ref _p2Trail);

        _comic.Begin(transform);
        LifeBarShapes(match.P1, _p1Trail, leftSide: true, tick);
        LifeBarShapes(match.P2, _p2Trail, leftSide: false, tick);
        TimerShapes(match, tick);
        PowerBarShapes(match.P1, leftSide: true, tick);
        PowerBarShapes(match.P2, leftSide: false, tick);
        var banner = BannerText(match);
        if (banner != null)
            BannerShapes(match, banner, tick);
        if (Title.Length > 0)
        {
            var size = _small.Measure(Title, 0.8f);
            _comic.Panel(CentreX - size.X / 2 - 16, BarTop + BarHeight + 40, size.X + 32, 26, 6, Paper, border: 2, shadow: 4);
        }
        _comic.Flush();

        LifeBarWords(batch, match.P1, leftSide: true, tick);
        LifeBarWords(batch, match.P2, leftSide: false, tick);
        TimerWords(batch, match, tick);
        DrawRoundWins(batch, match);
        PowerBarWords(batch, match.P1, leftSide: true, tick);
        PowerBarWords(batch, match.P2, leftSide: false, tick);
        if (banner != null)
            BannerWords(batch, match, banner);
        if (Title.Length > 0)
            _small.DrawCentred(batch, Title, new Vector2(CentreX, BarTop + BarHeight + 53), ComicUi.Ink, 0.8f);
    }

    private static void UpdateTrail(Fighter fighter, ref float trail)
    {
        float life = Math.Clamp(fighter.Life / (float)fighter.MaxLife, 0f, 1f);
        trail = life >= trail ? life : Math.Max(life, trail - 0.006f);
    }

    // ---- life bars (they drain from the outside in, towards the timer) ----

    private static float BarLeft(bool leftSide) => leftSide ? CentreX - 60 - BarWidth : CentreX + 60;

    // P1's bar leans one way and P2's the other, so the two frame the timer
    private static float BarSlant(bool leftSide) => leftSide ? Slant : -Slant;

    private void LifeBarShapes(Fighter fighter, float trail, bool leftSide, long tick)
    {
        float life = Math.Clamp(fighter.Life / (float)fighter.MaxLife, 0f, 1f);
        float left = BarLeft(leftSide), slant = BarSlant(leftSide);

        _comic.Panel(left, BarTop, BarWidth, BarHeight, slant, new Color(18, 14, 18), border: 3, shadow: 6);

        // fill from the outside end: P1's from the right of their bar, P2's from the left
        (float From, float To) Span(float amount) => leftSide ? (1f - amount, 1f) : (0f, amount);

        var (tf, tt) = Span(trail);
        _comic.SlantedPart(left, BarTop, BarWidth, BarHeight, slant, tf, tt, ForgeColours.Steel * 0.85f);

        // overheated: the bar runs white-hot and flickers
        var fill = fighter.Overheated
            ? Color.Lerp(ForgeColours.Ember, ForgeColours.Heat, 0.5f + 0.5f * MathF.Sin(tick * 0.35f))
            : ForgeColours.Molten;
        var (lf, lt) = Span(life);
        _comic.SlantedPart(left, BarTop, BarWidth, BarHeight, slant, lf, lt, fill);

        // a hard highlight band along the top third, the way a comic would ink a shine
        _comic.SlantedPart(left + slant * 0.66f, BarTop, BarWidth, BarHeight * 0.34f, slant * 0.34f, lf, lt, Color.White * 0.28f);

        // the name, in a paper caption under the bar
        var size = _small.Measure(NameOf(fighter), 0.8f);
        float x = leftSide ? left : left + BarWidth - size.X - 24;
        _comic.Panel(x, BarTop + BarHeight + 10, size.X + 24, 24, slant * 0.5f, Paper, border: 2, shadow: 4);
    }

    private void LifeBarWords(SpriteBatch batch, Fighter fighter, bool leftSide, long tick)
    {
        float left = BarLeft(leftSide);
        var name = NameOf(fighter);
        var size = _small.Measure(name, 0.8f);
        float x = leftSide ? left + 12 : left + BarWidth - size.X - 12;
        _small.Draw(batch, name, new Vector2(x, BarTop + BarHeight + 13), ComicUi.Ink, 0.8f);

        if (fighter.Overheated)
        {
            var colour = Color.Lerp(ForgeColours.Ember, ForgeColours.Heat, 0.5f + 0.5f * MathF.Sin(tick * 0.35f));
            var hot = new Vector2(leftSide ? left + BarWidth - 70 : left + 70, BarTop + BarHeight + 24);
            ComicText.Inked(batch, _small, "OVERHEAT", hot, colour, 0.8f, 2);
        }
    }

    private static string NameOf(Fighter fighter) => $"P{fighter.PlayerNumber}  {fighter.Character.DisplayName.ToUpperInvariant()}";

    // ---- the timer, in a starburst ----

    private void TimerShapes(Match match, long tick)
    {
        bool hurry = !match.Rules.Training && match.TimeLeft <= 10 && match.Phase == MatchPhase.Fighting;
        float pop = hurry && (tick / 15) % 2 == 0 ? 6 : 0;
        _comic.Burst(new Vector2(CentreX, BarTop + 14), 40 + pop, 54 + pop, 10, tick * 0.004f, hurry ? ForgeColours.Ember : ForgeColours.Molten);
        _comic.Dot(new Vector2(CentreX, BarTop + 14), 36, ComicUi.Ink, 24);
        _comic.Dot(new Vector2(CentreX, BarTop + 14), 33, new Color(20, 16, 20), 24);
    }

    private void TimerWords(SpriteBatch batch, Match match, long tick)
    {
        var centre = new Vector2(CentreX, BarTop + 14);
        // no clock in the Combat Lab
        if (match.Rules.Training)
        {
            ComicText.Extruded(batch, _big, "--", centre, ForgeColours.Steel * 0.7f, ForgeColours.Molten, 0.55f, depth: 3, ink: 2);
            return;
        }
        bool hurry = match.TimeLeft <= 10 && match.Phase == MatchPhase.Fighting && (tick / 15) % 2 == 0;
        ComicText.Extruded(batch, _big, match.TimeLeft.ToString("00"), centre,
            hurry ? ForgeColours.Heat : ForgeColours.Steel, hurry ? ForgeColours.Ember : ForgeColours.Molten, 0.58f, depth: 3, ink: 2);
    }

    // a little cherry for each round won, inked
    private void DrawRoundWins(SpriteBatch batch, Match match)
    {
        for (int i = 0; i < match.Rules.RoundsToWin; i++)
        {
            DrawWinDot(batch, new Vector2(CentreX - 84 - i * 22, BarTop + BarHeight + 22), match.P1Wins > i);
            DrawWinDot(batch, new Vector2(CentreX + 84 + i * 22, BarTop + BarHeight + 22), match.P2Wins > i);
        }
    }

    private void DrawWinDot(SpriteBatch batch, Vector2 centre, bool won)
    {
        _primitives.Dot(batch, centre, 9, ComicUi.Ink);
        if (won)
        {
            _primitives.Dot(batch, centre, 16, ForgeColours.Molten * 0.4f, soft: true);
            _primitives.Dot(batch, centre, 7, ForgeColours.Molten);
            _primitives.Dot(batch, centre + new Vector2(-2, -2), 2, Color.White * 0.8f);
        }
        else
        {
            _primitives.Dot(batch, centre, 7, new Color(50, 44, 50));
        }
    }

    // ---- the Forge Meter ----

    private const float PowerWidth = 260, PowerHeight = 12, PowerTop = 680;

    private static float PowerLeft(bool leftSide) => leftSide ? 40 : CherryForgeGame.CanvasWidth - 40 - PowerWidth;

    private void PowerBarShapes(Fighter fighter, bool leftSide, long tick)
    {
        float left = PowerLeft(leftSide), slant = BarSlant(leftSide) * 0.6f;
        float fraction = fighter.MaxPower > 0 ? fighter.Power / (float)fighter.MaxPower : 0;
        var ready = fighter.ControlEnabled ? fighter.ReadyForgeMove : null;
        float pulse = 0.5f + 0.5f * MathF.Sin(tick * 0.2f);

        // ready: the meter's ink burns molten, like an X-ray bar lighting up
        var ink = ready != null ? Color.Lerp(ForgeColours.Molten, ForgeColours.Heat, pulse) : ComicUi.Ink;
        _comic.Panel(left, PowerTop, PowerWidth, PowerHeight, slant, new Color(18, 14, 18), border: ready != null ? 4 : 3, shadow: 4, ink: ink);
        var (from, to) = leftSide ? (0f, fraction) : (1 - fraction, 1f);
        _comic.SlantedPart(left, PowerTop, PowerWidth, PowerHeight, slant, from, to, ForgeColours.Ember);

        // a divider between each bar
        for (int level = 1000; level < fighter.MaxPower; level += 1000)
        {
            float at = level / (float)fighter.MaxPower;
            _comic.SlantedPart(left, PowerTop, PowerWidth, PowerHeight, slant, at - 0.004f, at + 0.004f, ComicUi.Ink);
        }
    }

    private void PowerBarWords(SpriteBatch batch, Fighter fighter, bool leftSide, long tick)
    {
        float left = PowerLeft(leftSide);
        var ready = fighter.ControlEnabled ? fighter.ReadyForgeMove : null;
        float pulse = 0.5f + 0.5f * MathF.Sin(tick * 0.2f);
        string label = ready != null
            ? $"FORGE {fighter.Power / 1000}   {ready.CommandName.ToUpperInvariant()} READY"
            : $"FORGE {fighter.Power / 1000}";
        var colour = ready != null ? Color.Lerp(ForgeColours.Ember, ForgeColours.Heat, pulse) : ForgeColours.Steel * 0.9f;
        var size = _small.Measure(label, 0.8f);
        var topLeft = new Vector2(leftSide ? left : left + PowerWidth - size.X, PowerTop - 26);
        ComicText.InkedLeft(batch, _small, label, topLeft, colour, 0.8f, 2);
    }

    // ---- ROUND 1 / FIGHT! / K.O. ----

    private static string? BannerText(Match match) => match.Phase switch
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

    private float BannerScale(Match match, string text)
    {
        // pops in big, then settles
        float scale = 1f + Math.Max(0, 8 - match.PhaseTime) * 0.06f;
        if (match.Phase == MatchPhase.MatchOver)
            scale *= 0.85f;
        if (text.Length > 14)
            scale *= 0.7f;
        if (match.Phase == MatchPhase.Meltdown && match.FinishEffect != null)
            scale = 1f + Math.Max(0, 58 - match.TicksSinceFinish) * 0.05f;
        return scale;
    }

    private static readonly Vector2 BannerCentre = new(CentreX, 300);

    private void BannerShapes(Match match, string text, long tick)
    {
        float scale = BannerScale(match, text);
        var size = _big.Measure(text, scale);
        bool shout = text is "FIGHT!" or "K.O." or "MELTDOWN";

        // speed lines out of the middle of the screen, then a burst (short shouts) or a long slanted caption
        _comic.SpeedLines(BannerCentre, size.X * 0.4f, 900, 48, tick * 0.003f, ForgeColours.Molten * 0.28f, 0.012f);
        if (shout)
        {
            float r = Math.Max(size.X, size.Y * 2) * 0.62f;
            _comic.Burst(BannerCentre, r, r * 1.35f, 14, tick * 0.01f, ForgeColours.Molten, border: 6);
        }
        else
        {
            _comic.Panel(BannerCentre.X - size.X / 2 - 50, BannerCentre.Y - size.Y / 2 - 12, size.X + 100, size.Y + 24, 18,
                new Color(20, 16, 20) * 0.95f, border: 4, shadow: 8);
        }

        // the Meltdown window counts down under the words, burning away from both ends
        if (match.StrikeWhileHot)
        {
            float left = match.MeltdownTimeLeft / (float)Match.MeltdownWindow;
            float barWidth = 420 * left;
            _comic.Panel(CentreX - barWidth / 2, BannerCentre.Y + size.Y / 2 + 30, barWidth, 10, 6, ForgeColours.Heat, border: 3, shadow: 4);
        }

        if (match.Phase == MatchPhase.MatchOver && match.PhaseTime > 60)
        {
            var hint = _small.Measure(MatchOverHint, 1f);
            _comic.Panel(CentreX - hint.X / 2 - 18, BannerCentre.Y + size.Y / 2 + 34, hint.X + 36, 30, 8, Paper, border: 2, shadow: 5);
        }
    }

    private void BannerWords(SpriteBatch batch, Match match, string text)
    {
        float scale = BannerScale(match, text);
        var size = _big.Measure(text, scale);
        bool shout = text is "FIGHT!" or "K.O." or "MELTDOWN";
        ComicText.Extruded(batch, _big, text, BannerCentre, shout ? Color.White : ForgeColours.Steel,
            shout ? new Color(120, 24, 16) : ForgeColours.Molten, scale, depth: 8, ink: 4);

        if (match.Phase == MatchPhase.MatchOver && match.PhaseTime > 60)
            _small.DrawCentred(batch, MatchOverHint, BannerCentre + new Vector2(0, size.Y / 2 + 49), ComicUi.Ink);
    }

    private static bool IsFinalRound(Match match) =>
        match.P1Wins == match.Rules.RoundsToWin - 1 && match.P2Wins == match.Rules.RoundsToWin - 1;
}
