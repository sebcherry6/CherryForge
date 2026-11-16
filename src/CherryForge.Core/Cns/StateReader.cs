using System.Text.RegularExpressions;
using CherryForge.Core.Text;

namespace CherryForge.Core.Cns;

// Pulls state definitions out of CNS files.
//
// [Statedef 200]               <- the state header: type, physics, anim, velset, poweradd
// type = S
// anim = 200
//
// [State 200, 1]               <- controllers that belong to the state above
// type = HitDef
// trigger1 = AnimElem = 3
// damage = 23, 0
//
// Only HitDef, PosAdd and VelSet are read for now. Their triggers are only understood
// when they're "Time = 0" or "AnimElem = N" - which covers most normal attacks and specials.
public static partial class StateReader
{
    public static void ReadInto(IniFile file, Dictionary<int, StateDefinition> states)
    {
        StateBuilder? current = null;

        foreach (var section in file.Sections)
        {
            if (section.NameStartsWith("statedef"))
            {
                current?.AddTo(states);
                current = section.NumberInName() is int number ? new StateBuilder(number, section) : null;
                continue;
            }

            if (current != null && section.NameStartsWith("state "))
                current.AddController(section);
        }

        current?.AddTo(states);
    }

    // "Time = 0" -> 1, "AnimElem = 3" -> 3, anything else -> null
    internal static int? ActivationElement(IniSection controller)
    {
        var trigger = controller.Get("trigger1");
        if (trigger == null)
            return null;

        var animElem = AnimElemTrigger().Match(trigger);
        if (animElem.Success)
            return int.Parse(animElem.Groups[1].Value);

        return TimeZeroTrigger().IsMatch(trigger) ? 1 : null;
    }

    [GeneratedRegex(@"^\s*animelem\s*=\s*(\d+)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex AnimElemTrigger();

    [GeneratedRegex(@"^\s*time\s*=\s*0\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex TimeZeroTrigger();

    private sealed class StateBuilder
    {
        private readonly int _number;
        private readonly IniSection _header;
        private readonly List<HitDefinition> _hitDefs = new();
        private readonly List<AnimElemStep> _steps = new();

        public StateBuilder(int number, IniSection header)
        {
            _number = number;
            _header = header;
        }

        public void AddController(IniSection controller)
        {
            var type = controller.GetText("type").ToLowerInvariant();

            if (type == "hitdef")
            {
                // a HitDef with a trigger we can't read yet still switches on at the start
                int element = ActivationElement(controller) ?? 1;

                // some states have a second HitDef on the same element for special cases (counter hits etc),
                // the first one is the normal version
                if (_hitDefs.All(h => h.ActivationElement != element))
                    _hitDefs.Add(HitDefinition.FromSection(controller, element));
            }
            else if (type is "posadd" or "velset" && ActivationElement(controller) is int stepElement)
            {
                var kind = type == "posadd" ? AnimElemStepKind.PosAdd : AnimElemStepKind.VelSet;
                _steps.Add(new AnimElemStep(stepElement, kind, ReadOptional(controller, "x"), ReadOptional(controller, "y")));
            }
        }

        public void AddTo(Dictionary<int, StateDefinition> states)
        {
            var velSet = _header.Has("velset") ? _header.GetFloats("velset", 2, 0) : null;

            // later files don't replace states an earlier file already defined
            states.TryAdd(_number, new StateDefinition
            {
                Number = _number,
                Type = FirstLetter(_header.GetText("type", "S"), 'S'),
                Physics = FirstLetter(_header.GetText("physics", "N"), 'N'),
                Anim = _header.Has("anim") ? _header.GetInt("anim", _number) : null,
                VelSetX = velSet?[0],
                VelSetY = velSet?[1],
                PowerAdd = _header.GetInt("poweradd", 0),
                HitDefs = _hitDefs.OrderBy(h => h.ActivationElement).ToList(),
                Steps = _steps
            });
        }

        private static float? ReadOptional(IniSection section, string key) =>
            MugenText.TryParseFloat(section.Get(key), out float value) ? value : null;

        private static char FirstLetter(string text, char fallback) =>
            text.Length > 0 ? char.ToUpperInvariant(text.Trim()[0]) : fallback;
    }
}
