using CherryForge.Core.Fight;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// Lifebars, ki, timer, round wins, the combo counter and the big ROUND / FIGHT / K.O. calls, built as real 3D
// gunmetal panels (MetalUi): each side's panel leans back into the screen, swung on the end by the timer.
// The bars are channels sunk into the metal with light in them, and the lettering sits on the plates.
//
// P1's panels are laid out in canvas pixels below; P2's are the mirror image. Life drains from the outside in,
// so what's left always hugs the timer - and the ki bar runs right under it, the same way.
public sealed class HudRenderer
{
    private const float Width = CherryForgeGame.CanvasWidth;
    private const float CentreX = Width / 2f;

    // how far each side's panels lean back, swung round the end nearest the middle, and tipped back a touch
    private const float Yaw = 0.09f, Pitch = 0.06f;

    // P1's life panel
    private const float PanelTop = 18, PanelBottom = 78, PanelInner = 588, PanelDepth = 16;
    private const float LifeTop = 28, LifeBottom = 52, LifeInner = 576;
    private const float KiTop = 58, KiBottom = 69, KiOuter = 250;
    private static readonly Vector2 PanelPivot = new(PanelInner, 48);

    // the timer
    private static readonly Vector2 TimerCentre = new(CentreX, 50);

    private static readonly Color Lettering = new(225, 232, 240);
    private static readonly Color Dim = new(150, 160, 172);
    private static readonly Color P1Accent = new(255, 120, 44);
    private static readonly Color P2Accent = new(80, 170, 255);

    // life burns amber like a lit tube: near white along the top, darker underneath
    private static readonly Color LifeTopColour = new(255, 250, 225);
    private static readonly Color LifeMiddle = new(255, 214, 120);
    private static readonly Color LifeBottomColour = new(190, 110, 40);
    // what was just lost stays red a moment before it drains away
    private static readonly Color DamageTop = new(255, 70, 60);
    private static readonly Color DamageMiddle = new(220, 30, 40);
    private static readonly Color DamageBottom = new(120, 10, 18);

    private readonly MetalUi _metal;
    private readonly BitmapFont _small;
    private readonly BitmapFont _big;

    // what to say under "P1 WINS THE MATCH", and a title over the fight (story fights)
    public string MatchOverHint { get; set; } = "Press Enter to choose your fighters again";
    public string Title { get; set; } = "";

    // set by the fight screen: each fighter's ki colour
    public Func<Fighter, Color> KiColour { get; set; } = _ => new Color(120, 200, 255);

    // the red "recent damage" part of each bar catches up to the real life slowly
    private float _p1Trail = 1f;
    private float _p2Trail = 1f;

    // a panel jolts when its fighter gets hit, harder the more it took
    private readonly int[] _lastLife = { -1, -1, -1 };
    private readonly float[] _jolt = new float[3];
    private readonly Random _random = new(5);

    public HudRenderer(MetalUi metal, BitmapFont small, BitmapFont big)
    {
        _metal = metal;
        _small = small;
        _big = big;
    }

    // transform = the canvas transform the batch was begun with
    public void Draw(SpriteBatch batch, Match match, long tick, Matrix transform)
    {
        UpdateTrail(match.P1, ref _p1Trail);
        UpdateTrail(match.P2, ref _p2Trail);
        UpdateJolt(match.P1);
        UpdateJolt(match.P2);

        _metal.Begin(transform);
        LifePanel(match, match.P1, _p1Trail, left: true, tick);
        LifePanel(match, match.P2, _p2Trail, left: false, tick);
        Timer(match, tick);
        UpdateCombo(match.P1, match.P2);
        UpdateCombo(match.P2, match.P1);
        ComboCounter(match.P1, left: true);
        ComboCounter(match.P2, left: false);
        if (Title.Length > 0)
            TitlePlate();
        var banner = BannerText(match);
        if (banner != null)
            BannerShapes(match, banner, tick);
        _metal.Flush();

        if (banner != null)
            BannerWords(batch, match, banner);
    }

    private static void UpdateTrail(Fighter fighter, ref float trail)
    {
        float life = Math.Clamp(fighter.Life / (float)fighter.MaxLife, 0f, 1f);
        trail = life >= trail ? life : Math.Max(life, trail - 0.006f);
    }

    private void UpdateJolt(Fighter fighter)
    {
        int n = fighter.PlayerNumber;
        if (_lastLife[n] >= 0 && fighter.Life < _lastLife[n])
            _jolt[n] = Math.Min(10f, _jolt[n] + 2f + (_lastLife[n] - fighter.Life) / 12f);
        _lastLife[n] = fighter.Life;
        _jolt[n] *= 0.82f;
    }

    private Vector2 Jolt(Fighter fighter)
    {
        float j = _jolt[fighter.PlayerNumber];
        return j < 0.2f ? Vector2.Zero : new Vector2((_random.NextSingle() - 0.5f) * j, (_random.NextSingle() - 0.5f) * j * 0.6f);
    }

    // ---- laying things out on either side ----

    private static Vector2 V(float x, float y) => new(x, y);

    // P1's x, or the same place mirrored for P2
    private static float X(bool left, float x) => left ? x : Width - x;

    private static Vector2[] Side(bool left, params Vector2[] points)
    {
        if (!left)
            for (int i = 0; i < points.Length; i++)
                points[i] = new Vector2(Width - points[i].X, points[i].Y);
        return points;
    }

    // a panel's lean: P2's swings the other way round its own end
    private static Matrix Lean(bool left, Vector2 pivot, Vector2 shift = default) =>
        CanvasCamera.Tilt(new Vector2(X(left, pivot.X), pivot.Y), left ? -Yaw : Yaw, Pitch)
        * Matrix.CreateTranslation(shift.X, shift.Y, 0f);

    private static MetalUi.Align Outward(bool left) => left ? MetalUi.Align.Left : MetalUi.Align.Right;

    // the life panel's outer end slopes, wider at the bottom
    private static float Outer(float y) => 56 - (y - PanelTop) * 16f / 60f;

    // ---- life, ki, name and round wins ----

    private void LifePanel(Match match, Fighter fighter, float trail, bool left, long tick)
    {
        float life = Math.Clamp(fighter.Life / (float)fighter.MaxLife, 0f, 1f);
        var accent = left ? P1Accent : P2Accent;
        _metal.World = Lean(left, PanelPivot, Jolt(fighter));

        // the housing, and the tab hanging under it with the name on
        _metal.Prism(Side(left, V(56, PanelTop), V(PanelInner, PanelTop), V(PanelInner, PanelBottom), V(40, PanelBottom)),
            PanelDepth, 4, MetalUi.Gunmetal);
        _metal.Prism(Side(left, V(Outer(78) + 2, 76), V(300, 76), V(290, 100), V(Outer(100) + 2, 100)), 10, 3, MetalUi.GunmetalDark);

        // the life channel
        float floor = _metal.Well(Side(left, V(Outer(LifeTop) + 14, LifeTop), V(LifeInner, LifeTop), V(LifeInner, LifeBottom),
            V(Outer(LifeBottom) + 14, LifeBottom)), -PanelDepth, 6, 3, MetalUi.Wall, MetalUi.Recess);

        // full health burns amber; nearly gone it throbs red; overheated it runs white-hot and flickers
        Color top = LifeTopColour, middle = LifeMiddle, bottom = LifeBottomColour, halo = new(255, 200, 110);
        if (fighter.Overheated)
        {
            float flicker = 0.5f + 0.5f * MathF.Sin(tick * 0.35f);
            top = Color.White;
            middle = Color.Lerp(LifeMiddle, new Color(255, 246, 220), flicker);
            bottom = Color.Lerp(LifeBottomColour, ForgeColours.Ember, flicker);
            halo = Color.Lerp(halo, Color.White, flicker);
        }
        else if (life < 0.25f)
        {
            float throb = 0.5f + 0.5f * MathF.Sin(tick * 0.3f);
            top = Color.Lerp(LifeTopColour, new Color(255, 180, 160), 0.5f);
            middle = Color.Lerp(LifeMiddle, new Color(255, 70, 50), 0.5f + throb * 0.5f);
            bottom = Color.Lerp(LifeBottomColour, new Color(150, 16, 20), 0.6f + throb * 0.4f);
            halo = Color.Lerp(halo, new Color(255, 40, 30), 0.5f + throb * 0.5f);
        }
        if (trail > life)
            LifeBand(left, trail, floor, DamageTop, DamageMiddle, DamageBottom);
        if (life > 0f)
        {
            LifeBand(left, life, floor - 0.2f, top, middle, bottom);
            _metal.Halo(Side(left, V(LifeEdge(life, LifeTop + 3), LifeTop + 3), V(LifeInner - 3, LifeTop + 3),
                V(LifeInner - 3, LifeBottom - 3), V(LifeEdge(life, LifeBottom - 3), LifeBottom - 3)), floor - 1, 10, halo * 0.35f);
        }
        // every tenth etched across the bar
        for (int i = 1; i < 10; i++)
        {
            float x = LifeEdge(i / 10f, LifeTop + 3);
            _metal.Fill(Side(left, V(x - 0.6f, LifeTop + 3), V(x + 0.6f, LifeTop + 3), V(x + 0.6f, LifeBottom - 3), V(x - 0.6f, LifeBottom - 3)),
                floor - 0.8f, Color.Black * 0.22f);
        }

        // vents at the outer end, under the bar
        for (int i = 0; i < 4; i++)
        {
            float vx = Outer(60) + 40 + i * 9;
            _metal.Well(Side(left, V(vx + 4, 60), V(vx + 7, 60), V(vx + 3, 70), V(vx, 70)), -PanelDepth, 2, 1, MetalUi.Wall, new Color(6, 7, 9));
        }

        KiBar(fighter, left, tick);

        // a line of the player's colour along the bottom of the face
        var strip = Side(left, V(Outer(74) + 6, 73.5f), V(582, 73.5f), V(582, 75), V(Outer(75) + 6, 75));
        _metal.Fill(strip, -PanelDepth - 0.3f, accent * 0.9f);
        _metal.Halo(strip, -PanelDepth - 0.4f, 5, accent * 0.3f);

        // a hex lamp for each round won, under the inner end
        int wins = left ? match.P1Wins : match.P2Wins;
        for (int i = 0; i < match.Rules.RoundsToWin; i++)
        {
            var at = V(X(left, 570 - i * 22), 90);
            _metal.Prism(MetalUi.Hexagon(at, 8), 5, 1.5f, MetalUi.GunmetalDark);
            if (i < wins)
            {
                _metal.Fill(MetalUi.Hexagon(at, 5), -5.5f, accent);
                _metal.Halo(MetalUi.Hexagon(at, 5), -6f, 8, accent * 0.5f);
            }
            else
                _metal.Fill(MetalUi.Hexagon(at, 5), -5.5f, new Color(22, 24, 28));
        }

        // the name on the tab: "P1  TEMPER", or "FLUX  P2" on the right
        string tag = left ? "P1" : "P2";
        string name = fighter.Character.DisplayName.ToUpperInvariant();
        float nameX = Outer(80) + 14;
        float gap = _small.Measure(tag + "  ", 0.78f).X;
        _metal.Text(_small, tag, V(X(left, nameX), 79), 0.78f, accent, -10.5f, Outward(left));
        _metal.Text(_small, name, V(X(left, nameX + gap), 79), 0.78f, Lettering, -10.5f, Outward(left));
        if (fighter.Overheated)
        {
            var hot = Color.Lerp(ForgeColours.Ember, ForgeColours.Heat, 0.5f + 0.5f * MathF.Sin(tick * 0.35f));
            _metal.Text(_small, "OVERHEAT", V(X(left, 282), 80), 0.66f, hot, -10.5f, left ? MetalUi.Align.Right : MetalUi.Align.Left);
        }
    }

    // where the life fill's outer edge is with "amount" left, at height y (it sits flush with the inner end)
    private static float LifeEdge(float amount, float y)
    {
        const float inner = LifeInner - 3;
        float outer = Outer(y) + 17.3f;
        return inner - amount * (inner - outer);
    }

    // the life bar, lit like a tube: two bands, top to middle and middle to bottom
    private void LifeBand(bool left, float amount, float z, Color top, Color middle, Color bottom)
    {
        const float a = LifeTop + 3, b = LifeBottom - 3, m = (a + b) / 2f;
        const float inner = LifeInner - 3;
        _metal.Fill(Side(left, V(LifeEdge(amount, a), a), V(inner, a), V(inner, m), V(LifeEdge(amount, m), m)), z, top, top, middle, middle);
        _metal.Fill(Side(left, V(LifeEdge(amount, m), m), V(inner, m), V(inner, b), V(LifeEdge(amount, b), b)), z, middle, middle, bottom, bottom);
    }

    // Ki: the one meter, a thinner channel under the life bar, filling from the same end, split into its four
    // bars. Full bars burn brighter than the one filling, and when the Forge button would fire something the
    // move's name lights up under the panel.
    private void KiBar(Fighter fighter, bool left, long tick)
    {
        float floor = _metal.Well(Side(left, V(KiOuter, KiTop), V(LifeInner, KiTop), V(LifeInner, KiBottom), V(KiOuter, KiBottom)),
            -PanelDepth, 4, 2, MetalUi.Wall, MetalUi.Recess);
        const float x0 = KiOuter + 2, x1 = LifeInner - 2;
        float fraction = Math.Clamp(fighter.Ki / (float)Fighter.MaxKi, 0f, 1f);
        var colour = KiColour(fighter);
        bool charging = fighter.IsCharging;
        float pulse = 0.5f + 0.5f * MathF.Sin(tick * 0.5f);
        if (charging)
            colour = Color.Lerp(colour, Color.White, pulse * 0.45f);
        var light = Color.Lerp(colour, Color.White, 0.35f);
        if (fraction > 0f)
        {
            float edge = x1 - fraction * (x1 - x0);
            var bar = Side(left, V(edge, KiTop + 2), V(x1, KiTop + 2), V(x1, KiBottom - 2), V(edge, KiBottom - 2));
            _metal.Fill(bar, floor, colour * 0.75f, colour * 0.75f, colour * 0.5f, colour * 0.5f);

            // the full bars on top of that, hotter, with a white core along the middle
            int full = fighter.Ki / Fighter.KiPerBar;
            if (full > 0)
            {
                float fullEdge = x1 - full / (float)Fighter.MaxKi * Fighter.KiPerBar * (x1 - x0);
                var lit = Side(left, V(fullEdge, KiTop + 2), V(x1, KiTop + 2), V(x1, KiBottom - 2), V(fullEdge, KiBottom - 2));
                _metal.Fill(lit, floor - 0.1f, light, light, colour, colour);
                float mid = (KiTop + KiBottom) / 2f;
                _metal.Fill(Side(left, V(fullEdge + 1, mid - 0.8f), V(x1 - 1, mid - 0.8f), V(x1 - 1, mid + 0.8f), V(fullEdge + 1, mid + 0.8f)),
                    floor - 0.2f, Color.White * 0.7f);
            }
            _metal.Halo(bar, floor - 1, charging ? 11 : 7 + full, colour * (charging ? 0.55f : 0.32f + full * 0.05f));
        }
        for (int level = Fighter.KiPerBar; level < Fighter.MaxKi; level += Fighter.KiPerBar)
        {
            float x = x1 - level / (float)Fighter.MaxKi * (x1 - x0);
            _metal.Fill(Side(left, V(x - 1.2f, KiTop + 1), V(x + 1.2f, KiTop + 1), V(x + 1.2f, KiBottom - 1), V(x - 1.2f, KiBottom - 1)),
                floor - 0.4f, MetalUi.Recess);
        }

        string label = charging ? $"KI {fighter.Ki / Fighter.KiPerBar}  POWERING UP" : $"KI {fighter.Ki / Fighter.KiPerBar}";
        var words = Color.Lerp(KiColour(fighter), Lettering, 0.45f);
        if (charging)
            words = Color.Lerp(words, Color.White, pulse);
        _metal.Text(_small, label, V(X(left, KiOuter - 8), 54.5f), 0.62f, words, -PanelDepth - 0.2f,
            left ? MetalUi.Align.Right : MetalUi.Align.Left);

        // what Forge would do right now, under the panel between the name tab and the round lamps
        var ready = fighter.ControlEnabled ? fighter.ReadyForgeMove : null;
        if (ready != null)
        {
            string name = $"{ready.CommandName.ToUpperInvariant()} READY";
            float size = Math.Min(0.7f, 200f / Math.Max(1f, _small.Measure(name, 1f).X));
            float glow = 0.5f + 0.5f * MathF.Sin(tick * 0.2f);
            var hot = Color.Lerp(ForgeColours.Ember, ForgeColours.Heat, glow);
            _metal.Text(_small, name, V(X(left, 312), 80), size, hot, -PanelDepth - 0.2f, Outward(left));
            _metal.Text(_small, name, V(X(left, 312), 80), size, hot * (0.3f + glow * 0.3f), -PanelDepth - 0.3f, Outward(left), glow: true);
        }
    }

    // ---- the timer: a hex housing in the middle, the digits lit inside it ----

    private void Timer(Match match, long tick)
    {
        _metal.World = Matrix.Identity;
        _metal.Prism(MetalUi.Hexagon(TimerCentre, 54), 26, 7, MetalUi.Gunmetal);
        float floor = _metal.Well(MetalUi.Hexagon(TimerCentre, 41), -26, 8, 4, MetalUi.Wall, new Color(8, 9, 11));

        bool hurry = !match.Rules.Training && match.TimeLeft <= 10 && match.Phase == MatchPhase.Fighting;
        bool flash = hurry && (tick / 15) % 2 == 0;
        // no clock in the Combat Lab
        string digits = match.Rules.Training ? "--" : match.TimeLeft.ToString("00");
        var face = flash ? new Color(255, 90, 80) : hurry ? new Color(255, 200, 190) : new Color(240, 248, 255);
        var glow = hurry ? new Color(255, 40, 40) : new Color(60, 160, 255);
        var at = V(CentreX, TimerCentre.Y - _big.LineHeight * 0.95f / 2f + 2);
        _metal.Text(_big, digits, at, 0.95f, face, floor - 0.1f, MetalUi.Align.Centre);
        _metal.Text(_big, digits, at, 0.95f, glow * (flash ? 0.8f : 0.5f), floor - 0.2f, MetalUi.Align.Centre, glow: true);

        // the glass's two lower edges lit, red when time's running out (the hexagon starts at its bottom point)
        var lip = MetalUi.Hexagon(TimerCentre, 41.5f);
        foreach (var (from, to) in new[] { (5, 0), (0, 1) })
        {
            var a = lip[from];
            var b = lip[to];
            var n = Vector2.Normalize((a + b) / 2f - TimerCentre);
            _metal.Fill(new[] { a - n * 0.8f, b - n * 0.8f, b + n * 0.8f, a + n * 0.8f }, -26.4f, glow * 0.8f);
        }

        string round = match.Rules.Training ? "COMBAT LAB" : $"ROUND {match.RoundNumber}";
        _metal.Text(_small, round, V(CentreX, 106), 0.55f, Dim, -2f, MetalUi.Align.Centre);
    }

    // a plate under the timer for a story or online title
    private void TitlePlate()
    {
        _metal.World = Matrix.Identity;
        float width = _small.Measure(Title, 0.74f).X + 36;
        _metal.Prism(MetalUi.Chamfered(CentreX - width / 2, 122, width, 24, 6), 8, 2.5f, MetalUi.GunmetalDark);
        _metal.Text(_small, Title, V(CentreX, 124), 0.74f, Lettering, -8.3f, MetalUi.Align.Centre);
    }

    // ---- the combo counter: on the side of whoever's landing it, with the damage it's done ----

    private readonly int[] _comboHits = new int[3];
    private readonly int[] _comboDamage = new int[3];
    private readonly int[] _comboStart = new int[3];
    private readonly int[] _comboFade = new int[3];
    private readonly float[] _comboPop = new float[3];
    private readonly bool[] _wasInCombo = new bool[3];
    private readonly int[] _lifeBefore = { -1, -1, -1 };

    // "attacker" is the one landing it, "victim" the one stuck in it
    private void UpdateCombo(Fighter attacker, Fighter victim)
    {
        int a = attacker.PlayerNumber, v = victim.PlayerNumber;
        if (_lifeBefore[v] < 0)
            _lifeBefore[v] = victim.Life;

        bool inCombo = victim.InCombo;
        if (inCombo)
        {
            // a new one: start counting the damage from what they had before the first hit
            if (!_wasInCombo[a])
            {
                _comboStart[a] = _lifeBefore[v];
                _comboHits[a] = 0;
            }
            if (victim.ComboHits > _comboHits[a])
                _comboPop[a] = 1f;
            _comboHits[a] = victim.ComboHits;
            _comboDamage[a] = Math.Max(0, _comboStart[a] - victim.Life);
            _comboFade[a] = 70;
        }
        else if (_comboFade[a] > 0)
        {
            _comboFade[a]--;
        }

        _wasInCombo[a] = inCombo;
        _comboPop[a] *= 0.82f;
        _lifeBefore[v] = victim.Life;
    }

    private void ComboCounter(Fighter attacker, bool left)
    {
        int a = attacker.PlayerNumber;
        if (_comboHits[a] < 2 || _comboFade[a] <= 0)
            return;

        _metal.World = Matrix.Identity;
        float alpha = Math.Min(1f, _comboFade[a] / 20f);
        var accent = left ? P1Accent : P2Accent;
        var align = left ? MetalUi.Align.Left : MetalUi.Align.Right;
        float x = X(left, 54);
        float scale = 1.05f + _comboPop[a] * 0.35f;

        string hits = _comboHits[a].ToString();
        var at = V(x, 168 - _comboPop[a] * 8);
        _metal.Text(_big, hits, at, scale, Color.Lerp(accent, Color.White, 0.55f + _comboPop[a] * 0.45f) * alpha, -2f, align);
        _metal.Text(_big, hits, at, scale, accent * (0.6f * alpha), -2.1f, align, glow: true);

        float under = 168 + _big.LineHeight * 1.05f + 2;
        _metal.Text(_small, "HITS", V(x, under), 0.9f, Lettering * alpha, -2f, align);
        _metal.Text(_small, $"{_comboDamage[a]} DAMAGE", V(x, under + _small.LineHeight * 0.95f), 0.62f, Dim * alpha, -2f, align);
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

    private static bool Shout(string text) => text is "FIGHT!" or "K.O." or "MELTDOWN";

    private static float BannerScale(Match match, string text)
    {
        // pops in big, then settles (Orbitron's wide, so it's set bigger than the old lettering was)
        float scale = 1.5f + Math.Max(0, 8 - match.PhaseTime) * 0.09f;
        if (match.Phase == MatchPhase.MatchOver)
            scale *= 0.85f;
        if (text.Length > 14)
            scale *= 0.7f;
        if (match.Phase == MatchPhase.Meltdown && match.FinishEffect != null)
            scale = 1.5f + Math.Max(0, 58 - match.TicksSinceFinish) * 0.075f;
        return scale;
    }

    // how far the plate behind the words has opened (0-1)
    private static float Opened(Match match)
    {
        int time = match.Phase == MatchPhase.Meltdown && match.FinishEffect != null ? match.TicksSinceFinish - 50 : match.PhaseTime;
        float t = Math.Clamp(time / 8f, 0f, 1f);
        return 1f - (1f - t) * (1f - t);
    }

    private static readonly Vector2 BannerCentre = new(CentreX, 300);

    private void BannerShapes(Match match, string text, long tick)
    {
        _metal.World = Matrix.Identity;
        float scale = BannerScale(match, text);
        var size = _big.Measure(text, scale);
        float open = Opened(match);
        var c = BannerCentre;
        var red = new Color(255, 40, 48);

        if (Shout(text))
        {
            // a blade slashed across the screen behind the word, a red-hot edge along its foot
            float w = (size.X + 260) * (0.3f + 0.7f * open), h = size.Y * 0.8f + 24, lean = 26;
            _metal.Prism(new[] { V(c.X - w / 2 + lean, c.Y - h / 2), V(c.X + w / 2 + lean, c.Y - h / 2),
                V(c.X + w / 2 - lean, c.Y + h / 2), V(c.X - w / 2 - lean, c.Y + h / 2) }, 18, 5, MetalUi.GunmetalDark);
            float y = c.Y + h / 2 - 9;
            var edge = new[] { V(c.X - w / 2 - lean * 0.3f + 10, y), V(c.X + w / 2 - lean * 0.3f - 10, y),
                V(c.X + w / 2 - lean * 0.38f - 10, y + 2.5f), V(c.X - w / 2 - lean * 0.38f + 10, y + 2.5f) };
            float throb = 0.75f + 0.25f * MathF.Sin(tick * 0.4f);
            _metal.Fill(edge, -18.5f, red * throb);
            _metal.Halo(edge, -19f, 16, red * (0.45f * throb));
        }
        else
        {
            // a long bar with pointed ends, red lines along its top and bottom
            float w = (size.X + 140) * (0.2f + 0.8f * open), h = size.Y * 0.75f + 16;
            _metal.Prism(new[] { V(c.X - w / 2 - 22, c.Y), V(c.X - w / 2, c.Y - h / 2), V(c.X + w / 2, c.Y - h / 2),
                V(c.X + w / 2 + 22, c.Y), V(c.X + w / 2, c.Y + h / 2), V(c.X - w / 2, c.Y + h / 2) }, 14, 4, MetalUi.GunmetalDark);
            foreach (float y in new[] { c.Y - h / 2 + 6, c.Y + h / 2 - 8 })
            {
                var line = new[] { V(c.X - w / 2 + 12, y), V(c.X + w / 2 - 12, y), V(c.X + w / 2 - 12, y + 2), V(c.X - w / 2 + 12, y + 2) };
                _metal.Fill(line, -14.5f, red * 0.9f);
                _metal.Halo(line, -15f, 9, red * 0.3f);
            }
        }

        // the Meltdown window counts down under the words, burning away from both ends
        if (match.StrikeWhileHot)
        {
            float left = match.MeltdownTimeLeft / (float)Match.MeltdownWindow;
            float barWidth = 420 * left;
            float y = c.Y + size.Y / 2 + 34;
            var bar = new[] { V(CentreX - barWidth / 2, y), V(CentreX + barWidth / 2, y), V(CentreX + barWidth / 2, y + 8), V(CentreX - barWidth / 2, y + 8) };
            _metal.Fill(bar, -10f, ForgeColours.Heat, ForgeColours.Heat, ForgeColours.Ember, ForgeColours.Ember);
            _metal.Halo(bar, -10.5f, 14, ForgeColours.Ember * 0.5f);
        }

        if (match.Phase == MatchPhase.MatchOver && match.PhaseTime > 60)
        {
            float width = _small.Measure(MatchOverHint, 1f).X + 40;
            float y = c.Y + size.Y / 2 + 34;
            _metal.Prism(MetalUi.Chamfered(CentreX - width / 2, y, width, 32, 8), 10, 3, MetalUi.Gunmetal);
            _metal.Text(_small, MatchOverHint, V(CentreX, y + 3), 1f, Lettering, -10.3f, MetalUi.Align.Centre);
        }
    }

    // the words themselves in chrome, over the plates (drawn by the batch, after the 3D)
    private void BannerWords(SpriteBatch batch, Match match, string text)
    {
        float scale = BannerScale(match, text);
        bool shout = Shout(text);
        ComicText.Extruded(batch, _big, text, BannerCentre, shout ? Color.White : ForgeColours.Steel,
            shout ? new Color(255, 30, 40) : ForgeColours.Blood, scale, depth: 8, ink: 4);
    }

    private static bool IsFinalRound(Match match) =>
        match.P1Wins == match.Rules.RoundsToWin - 1 && match.P2Wins == match.Rules.RoundsToWin - 1;
}
