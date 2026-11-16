using System.Text.RegularExpressions;
using CherryForge.Core.Text;

namespace CherryForge.Core.Cmd;

// Builds a character's special move list from its CMD file.
//
// It reads every [Command], then walks the ChangeState controllers in [Statedef -1] looking for
//   value = 1000
//   triggerall = command = "QCF_x"
//   triggerall = power >= 330      (optional)
//   trigger1 = statetype = A       (optional, means it's an air move)
//
// Only commands with a motion (QCF, DP, double taps...) become special moves.
// Plain button presses are the normals, and those follow MUGEN's standard state numbers instead.
public static partial class MoveListReader
{
    public static IReadOnlyList<SpecialMove> Read(IniFile cmd)
    {
        var commands = ReadCommands(cmd);
        var moves = new List<SpecialMove>();
        bool inStatedefMinusOne = false;

        foreach (var section in cmd.Sections)
        {
            if (section.NameStartsWith("statedef"))
            {
                inStatedefMinusOne = section.NumberInName() == -1;
                continue;
            }

            if (!inStatedefMinusOne || !section.NameStartsWith("state "))
                continue;
            if (!section.GetText("type").Equals("ChangeState", StringComparison.OrdinalIgnoreCase))
                continue;
            if (!MugenText.TryParseInt(section.Get("value"), out int stateNumber))
                continue;

            var triggers = section.Entries
                .Where(e => e.Key.StartsWith("trigger", StringComparison.OrdinalIgnoreCase))
                .Select(e => e.Value)
                .ToList();

            var commandName = triggers.Select(t => CommandTrigger().Match(t)).FirstOrDefault(m => m.Success)?.Groups[1].Value;
            if (commandName == null || !commands.TryGetValue(commandName, out var variants))
                continue;

            var motions = variants.Where(c => c.HasMotion).ToList();
            if (motions.Count == 0)
                continue;

            var power = triggers.Select(t => PowerTrigger().Match(t)).FirstOrDefault(m => m.Success);
            bool inAir = triggers.Any(t => AirTrigger().IsMatch(t));

            moves.Add(new SpecialMove(
                stateNumber,
                commandName,
                motions,
                power != null ? int.Parse(power.Groups[1].Value) : 0,
                inAir));
        }

        return moves;
    }

    // several [Command] blocks can share a name (e.g. a move that works with x or y)
    private static Dictionary<string, List<CommandDefinition>> ReadCommands(IniFile cmd)
    {
        int defaultTime = cmd.FindOrEmpty("Defaults").GetInt("command.time", 15);
        var commands = new Dictionary<string, List<CommandDefinition>>(StringComparer.OrdinalIgnoreCase);

        foreach (var section in cmd.Sections.Where(s => s.Name.Equals("Command", StringComparison.OrdinalIgnoreCase)))
        {
            var name = section.GetText("name");
            var text = section.Get("command");
            if (name.Length == 0 || text == null)
                continue;

            var definition = CommandDefinition.Parse(name, text, section.GetInt("time", defaultTime));
            if (!commands.TryGetValue(name, out var list))
                commands[name] = list = new List<CommandDefinition>();
            list.Add(definition);
        }

        return commands;
    }

    [GeneratedRegex("command\\s*=\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase)]
    private static partial Regex CommandTrigger();

    [GeneratedRegex(@"power\s*>=?\s*(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex PowerTrigger();

    [GeneratedRegex(@"statetype\s*=\s*a\b", RegexOptions.IgnoreCase)]
    private static partial Regex AirTrigger();
}
