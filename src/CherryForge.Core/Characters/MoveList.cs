using CherryForge.Core.Cmd;
using CherryForge.Core.Fight;

namespace CherryForge.Core.Characters;

// A combo the move list suggests: steps are move names ("crouch-a"), special names ("Breaker")
// or "forge" for the Forge button, done one after the other.
public sealed record ComboDefinition(string Name, IReadOnlyList<string> Steps, string Note);

public sealed record MoveListEntry(string Name, string Input, string Cost = "", string Note = "");

public sealed record MoveListSection(string Title, IReadOnlyList<MoveListEntry> Entries);

// What the pause menu's move list shows for a fighter, built from the fighter's own data so it's
// always right. Inputs are written for facing right, with arrows and button names (LP, MK...).
public static class MoveList
{
    public static IReadOnlyList<MoveListSection> For(Character fighter)
    {
        var sections = new List<MoveListSection>();
        var specials = fighter.SpecialMoves.Where(m => !IsMovement(m)).ToList();

        var freeMoves = specials.Where(m => m.RequiredPower == 0 && m.RequiredKi == 0 && !m.IsMeltdown && !m.IsEnhanced).ToList();
        var free = freeMoves.Select(m => WithSimpleInput(Entry(m), m, freeMoves)).ToList();
        if (free.Count > 0)
            sections.Add(new MoveListSection("SPECIALS", free));

        var ki = specials.Where(m => m.RequiredKi > 0).OrderBy(m => m.RequiredKi).Select(Entry).ToList();
        if (ki.Count > 0)
            sections.Add(new MoveListSection("KI", ki));

        var enhanced = specials.Where(m => m.IsEnhanced).Select(Entry).ToList();
        if (enhanced.Count > 0)
            sections.Add(new MoveListSection("ENHANCED SPECIALS", enhanced));

        var meter = specials.Where(m => m.RequiredPower > 0 && !m.IsEnhanced).OrderBy(m => m.RequiredPower).Select(Entry).ToList();
        if (meter.Count > 0)
            sections.Add(new MoveListSection("FORGE ARTS & HEARTFIRE", meter));

        var meltdowns = specials.Where(m => m.IsMeltdown).Select(Entry).ToList();
        if (meltdowns.Count > 0)
            sections.Add(new MoveListSection("MELTDOWN", meltdowns));

        sections.Add(new MoveListSection("THE BASICS", Basics(fighter)));

        var combos = fighter.Combos.Select(c => new MoveListEntry(c.Name, ComboInput(fighter, c), "", c.Note)).ToList();
        if (combos.Count > 0)
            sections.Add(new MoveListSection("COMBOS TO TRY", combos));

        return sections;
    }

    // ---- entries ---------------------------------------------------------------------------

    private static MoveListEntry Entry(SpecialMove move)
    {
        // the motion first, then "or FORGE" if the Forge button fires it too
        var inputs = move.Commands.Where(c => c.HasMotion).Select(Input).ToList();
        if (move.Commands.Any(c => c.UsesForge && !c.HasMotion))
            inputs.Add("FORGE");

        string cost = move.IsMeltdown ? "" : move.RequiredKi > 0 ? $"{move.RequiredKi / Fighter.KiPerBar} KI" : move.RequiredPower switch
        {
            0 => "",
            >= 3000 => "3 BARS",
            >= 2000 => "2 BARS",
            _ => "1 BAR"
        };
        string note = move.IsMeltdown ? "In the STRIKE WHILE IT'S HOT window after a KO. Plays out in full"
            : move.RequiredPower >= 3000 && move.Note.Length == 0 ? "Land it and it plays out in full"
            : move.Note.Length > 0 ? move.Note
            : move.IsEnhanced ? "The stronger version - two buttons at once"
            : "";
        return new MoveListEntry(move.CommandName, string.Join("  or  ", inputs), cost, note);
    }

    // with simple inputs on, Forge + the direction a special's motion ends on does it
    // (the first special for each direction gets it)
    private static MoveListEntry WithSimpleInput(MoveListEntry entry, SpecialMove move, List<SpecialMove> free)
    {
        int group = Group(move.FinalDirection);
        bool first = group != 0 && free.First(m => Group(m.FinalDirection) == group) == move;
        if (!first)
            return entry;

        string shortcut = $"Simple inputs: FORGE + {Arrow(group)}";
        return entry with { Note = entry.Note.Length > 0 ? entry.Note + "   " + shortcut : shortcut };
    }

    private static int Group(int direction) => direction switch
    {
        3 or 6 or 9 => 6,
        1 or 4 or 7 => 4,
        2 => 2,
        _ => 0
    };

    private static List<MoveListEntry> Basics(Character fighter)
    {
        var basics = new List<MoveListEntry>();
        foreach (var move in fighter.SpecialMoves.Where(IsMovement))
            basics.Add(new MoveListEntry(move.CommandName, string.Join("  or  ", move.Commands.Select(Input))));

        basics.Add(new MoveListEntry("Block", "←  (hold)", "", "Hold away from your opponent"));
        basics.Add(new MoveListEntry("Block low", "↙  (hold)", "", "Stops low attacks"));

        if (HasThrow(fighter, 800))
            basics.Add(new MoveListEntry("Throw", "LP + LK", "", "Up close. Beats blocking"));
        if (HasThrow(fighter, 810))
            basics.Add(new MoveListEntry("Back throw", "← + LP + LK", "", "Throws them behind you"));
        if (HasThrow(fighter, 800))
            basics.Add(new MoveListEntry("Throw escape", "LP + LK", "", "Straight away when you're grabbed"));

        if (fighter.SpecialMoves.Any(m => m.Commands.Any(c => c.UsesForge)))
            basics.Add(new MoveListEntry("Forge", "FORGE", "", "Fires the best Forge move your meter can pay for, even mid-combo"));

        if (fighter.SpecialMoves.Any(m => m.RequiredKi > 0))
            basics.Add(new MoveListEntry("Power up", "↓ + FORGE  (hold)", "", "Charges your ki bar. You're wide open while you do it"));

        basics.Add(new MoveListEntry("Simple inputs", "FORGE + → / ← / ↓ / ↑", "",
            "Turn on in the main menu: specials without the motions, ↑ for your biggest ki attack"));

        basics.Add(new MoveListEntry("Cancel", "Normal  >  special", "", "A normal that hits can go straight into a special"));
        return basics;
    }

    private static bool IsMovement(SpecialMove move) => move.StateNumber is 100 or 105;

    private static bool HasThrow(Character fighter, int number) =>
        fighter.States.TryGetValue(number, out var state) && state.Grab != null;

    // ---- writing inputs ----------------------------------------------------------------------

    public static string Input(CommandDefinition command)
    {
        var parts = new List<string>();
        foreach (var step in command.Steps)
        {
            if (step.Direction != 0)
                parts.Add(Arrow(step.Direction));
            else
                parts.Add("+ " + Buttons(step.Buttons));
        }
        // "↓ ↘ → + LP", or just "FORGE" for the Forge button on its own
        return string.Join(" ", parts).TrimStart('+', ' ');
    }

    public static string Arrow(int direction) => direction switch
    {
        1 => "↙",
        2 => "↓",
        3 => "↘",
        4 => "←",
        6 => "→",
        7 => "↖",
        8 => "↑",
        9 => "↗",
        _ => ""
    };

    public static string Buttons(InputButtons buttons)
    {
        var names = new List<string>();
        if ((buttons & InputButtons.X) != 0) names.Add("LP");
        if ((buttons & InputButtons.Y) != 0) names.Add("MP");
        if ((buttons & InputButtons.Z) != 0) names.Add("HP");
        if ((buttons & InputButtons.A) != 0) names.Add("LK");
        if ((buttons & InputButtons.B) != 0) names.Add("MK");
        if ((buttons & InputButtons.C) != 0) names.Add("HK");
        if ((buttons & InputButtons.Forge) != 0) names.Add("FORGE");
        if ((buttons & InputButtons.Start) != 0) names.Add("START");
        return string.Join(" + ", names);
    }

    // a normal's name written as an input: "crouch-a" -> "↓ + LK", "air-y" -> "(jump) MP"
    public static string NormalInput(string moveName)
    {
        var parts = moveName.Split('-');
        if (parts.Length != 2 || parts[1].Length != 1)
            return moveName;

        string button = Buttons(parts[1] switch
        {
            "x" => InputButtons.X, "y" => InputButtons.Y, "z" => InputButtons.Z,
            "a" => InputButtons.A, "b" => InputButtons.B, "c" => InputButtons.C,
            _ => InputButtons.None
        });
        return parts[0] switch
        {
            "crouch" => "↓ + " + button,
            "air" => "(jump) " + button,
            _ => button
        };
    }

    private static string ComboInput(Character fighter, ComboDefinition combo) =>
        string.Join("  >  ", combo.Steps.Select(step =>
        {
            if (step.Equals("forge", StringComparison.OrdinalIgnoreCase))
                return "FORGE";
            var special = fighter.SpecialMoves.FirstOrDefault(m => m.CommandName.Equals(step, StringComparison.OrdinalIgnoreCase));
            if (special != null)
                return special.Commands.Where(c => c.HasMotion).Select(Input).FirstOrDefault() ?? "FORGE";
            return NormalInput(step);
        }));
}
