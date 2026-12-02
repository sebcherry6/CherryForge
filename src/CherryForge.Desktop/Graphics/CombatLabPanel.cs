using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// The Combat Lab's info panel on the left: the training settings, the last move's frame data
// and the combo counter. Drawn on the 1280x720 canvas.
public sealed class CombatLabPanel
{
    private const float Left = 28, Top = 128, Width = 330;

    private readonly Primitives _primitives;
    private readonly BitmapFont _small;

    public CombatLabPanel(Primitives primitives, BitmapFont small)
    {
        _primitives = primitives;
        _small = small;
    }

    public void Draw(SpriteBatch batch, Match match, DummyMode dummy, bool hitboxes, FrameDataTracker frames)
    {
        float y = Top + 12;
        _primitives.Rect(batch, Left, Top, Width, 292, ForgeColours.Obsidian * 0.82f);
        _primitives.Rect(batch, Left, Top, 4, 292, ForgeColours.Molten);

        Line(batch, "COMBAT LAB", ref y, ForgeColours.Ember, 0.85f);
        y += 4;
        Setting(batch, "F2  Dummy", DummyName(dummy), ref y);
        Setting(batch, "F3  Full meter", match.FullMeters ? "ON" : "OFF", ref y);
        Setting(batch, "F1  Hitboxes", hitboxes ? "ON" : "OFF", ref y);
        y += 10;

        if (frames.Last is { } last)
        {
            Line(batch, MoveTitle(match.P1, last.Move), ref y, ForgeColours.Steel, 0.8f);
            Setting(batch, "Startup", last.Startup > 0 ? last.Startup.ToString() : "-", ref y);
            Setting(batch, "Active", last.Active > 0 ? last.Active.ToString() : "-", ref y);
            Setting(batch, "Recovery", last.Recovery.ToString(), ref y);
            var (label, colour) = Advantage(last);
            Setting(batch, last.Blocked ? "On block" : "On hit", label, ref y, colour);
        }
        else
        {
            Line(batch, "Throw a move to see its frame data", ref y, ForgeColours.Steel * 0.5f, 0.7f);
            y += 96;
        }
        y += 10;

        bool live = frames.ComboHits > 0;
        int hits = live ? frames.ComboHits : frames.LastComboHits;
        int damage = live ? frames.ComboDamage : frames.LastComboDamage;
        if (hits > 0)
            Line(batch, $"{hits} HIT{(hits == 1 ? "" : "S")}   {damage} DAMAGE", ref y, live ? ForgeColours.Ember : ForgeColours.Steel * 0.7f, 0.85f);
    }

    private void Line(SpriteBatch batch, string text, ref float y, Color colour, float scale)
    {
        _small.Draw(batch, text, new Vector2(Left + 18, y), colour, scale);
        y += 26;
    }

    private void Setting(SpriteBatch batch, string name, string value, ref float y, Color? valueColour = null)
    {
        _small.Draw(batch, name, new Vector2(Left + 18, y), ForgeColours.Steel * 0.6f, 0.72f);
        _small.DrawRightAligned(batch, value, new Vector2(Left + Width - 18, y), valueColour ?? ForgeColours.Steel, 0.72f);
        y += 24;
    }

    private static (string Label, Color Colour) Advantage(FrameData data)
    {
        if (data.KnockedDown)
            return ("KNOCKDOWN", ForgeColours.Ember);
        if (data.Advantage is not int frames)
            return ("MISSED", ForgeColours.Steel * 0.5f);
        return frames switch
        {
            > 0 => ($"+{frames}", ForgeColours.Ember),
            < 0 => (frames.ToString(), ForgeColours.Molten),
            _ => ("0", ForgeColours.Steel)
        };
    }

    private static string DummyName(DummyMode mode) => mode switch
    {
        DummyMode.Crouch => "CROUCH",
        DummyMode.Jump => "JUMP",
        DummyMode.Block => "BLOCK ALL",
        DummyMode.Fight => "FIGHT BACK",
        _ => "STAND"
    };

    // a special's own name if it has one, otherwise the normal written out ("crouch-b" -> CROUCHING MEDIUM KICK)
    private static string MoveTitle(Fighter fighter, int move)
    {
        var special = fighter.Character.SpecialMoves.FirstOrDefault(s => s.StateNumber == move);
        if (special != null)
            return special.CommandName.ToUpperInvariant();

        var name = fighter.Character.States.TryGetValue(move, out var state) && state.Name.Length > 0
            ? state.Name
            : StandardNames.MoveName(move);

        var parts = name.Split('-');
        if (parts.Length == 2 && parts[1].Length == 1)
        {
            string stance = parts[0] switch { "stand" => "STANDING", "crouch" => "CROUCHING", "air" => "JUMPING", _ => parts[0].ToUpperInvariant() };
            string button = parts[1] switch
            {
                "x" => "LIGHT PUNCH", "y" => "MEDIUM PUNCH", "z" => "HEAVY PUNCH",
                "a" => "LIGHT KICK", "b" => "MEDIUM KICK", "c" => "HEAVY KICK",
                _ => parts[1].ToUpperInvariant()
            };
            return $"{stance} {button}";
        }
        return name.Replace('-', ' ').ToUpperInvariant();
    }
}
