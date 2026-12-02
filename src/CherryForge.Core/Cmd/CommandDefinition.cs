using CherryForge.Core.Fight;

namespace CherryForge.Core.Cmd;

// One [Command] from a CMD file, e.g.
//   name = "QCF_x"
//   command = ~D, DF, F, x
//
// Directions are stored as numpad numbers relative to facing (6 = forward, 2 = down, 3 = down-forward...).
// The hold ("/"), any-direction ("$") and "must follow immediately" (">") symbols aren't supported yet,
// so commands using them are kept but never match.
public sealed record CommandDefinition(string Name, IReadOnlyList<CommandStep> Steps, int TimeLimit, bool IsSupported)
{
    // true for motion inputs like QCF or double taps - plain button commands are handled as normals
    public bool HasMotion => IsSupported && Steps.Any(s => s.Direction != 0);

    // uses the Forge button - always a special, even without a motion
    public bool UsesForge => IsSupported && Steps.Any(s => (s.Buttons & InputButtons.Forge) != 0);

    public static CommandDefinition Parse(string name, string command, int timeLimit)
    {
        var steps = new List<CommandStep>();
        bool supported = true;

        foreach (var rawElement in command.Split(','))
        {
            var element = rawElement.Trim();
            if (element.Length == 0)
                continue;

            if (element.IndexOfAny(new[] { '$', '/', '>' }) >= 0)
                supported = false;

            // "~D" means "release down" and "~30$D" "hold down for 30 ticks then release" -
            // treating both as a plain direction is close enough for motions like QCF
            element = element.TrimStart('~').TrimStart('0', '1', '2', '3', '4', '5', '6', '7', '8', '9').TrimStart('$', '/', '>');

            int direction = DirectionFromName(element);
            if (direction != 0)
            {
                steps.Add(new CommandStep(direction, InputButtons.None));
                continue;
            }

            var buttons = ButtonsFromName(element);
            if (buttons == InputButtons.None)
                supported = false;
            steps.Add(new CommandStep(0, buttons));
        }

        // buttons are only understood as the final step
        if (steps.Count == 0 || steps.Take(steps.Count - 1).Any(s => s.Direction == 0))
            supported = false;

        return new CommandDefinition(name, steps, timeLimit, supported);
    }

    // case matters: upper case B is the back direction, lower case b is a button
    private static int DirectionFromName(string name) => name switch
    {
        "DB" => 1,
        "D" => 2,
        "DF" => 3,
        "B" => 4,
        "F" => 6,
        "UB" => 7,
        "U" => 8,
        "UF" => 9,
        _ => 0
    };

    private static InputButtons ButtonsFromName(string name)
    {
        var buttons = InputButtons.None;
        foreach (var part in name.Split('+'))
        {
            var button = part.Trim().ToLowerInvariant() switch
            {
                "a" => InputButtons.A,
                "b" => InputButtons.B,
                "c" => InputButtons.C,
                "x" => InputButtons.X,
                "y" => InputButtons.Y,
                "z" => InputButtons.Z,
                "s" => InputButtons.Start,
                "forge" => InputButtons.Forge,
                _ => InputButtons.None
            };
            if (button == InputButtons.None)
                return InputButtons.None;
            buttons |= button;
        }
        return buttons;
    }
}

// Either a direction (numpad 1-9, never 5) or a set of buttons pressed together.
public readonly record struct CommandStep(int Direction, InputButtons Buttons);
