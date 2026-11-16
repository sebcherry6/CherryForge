using System.Text.RegularExpressions;
using CherryForge.Core.Text;

namespace CherryForge.Core.Air;

// Reads AIR animation files.
//
// [Begin Action 200]          <- starts an animation
// Clsn2Default: 2             <- hurt boxes used by every frame after this, until replaced
//  Clsn2[0] = -13, 0, 16,-79
// Clsn1: 1                    <- attack box for the NEXT frame only
//  Clsn1[0] = 15,-80, 60,-70
// 200,0, 0,0, 5               <- group, number, x offset, y offset, ticks [, flip]
// Loopstart                   <- where to loop back to
public sealed partial class AirFile
{
    private readonly Dictionary<int, AirAction> _actions;

    public IReadOnlyDictionary<int, AirAction> Actions => _actions;

    private AirFile(Dictionary<int, AirAction> actions) => _actions = actions;

    public static AirFile Load(string path) => Parse(File.ReadAllText(path));

    public AirAction? Find(int number) => _actions.TryGetValue(number, out var action) ? action : null;

    public static AirFile Parse(string text)
    {
        var actions = new Dictionary<int, AirAction>();
        ActionBuilder? current = null;

        foreach (var rawLine in text.TrimStart('﻿').Split('\n'))
        {
            var line = MugenText.StripComment(rawLine).Trim();
            if (line.Length == 0)
                continue;

            var begin = BeginActionPattern().Match(line);
            if (begin.Success)
            {
                current?.AddTo(actions);
                current = new ActionBuilder(int.Parse(begin.Groups[1].Value));
                continue;
            }

            // anything before the first [Begin Action] (or other sections) is ignored
            if (current == null || line[0] == '[')
                continue;

            var header = ClsnHeaderPattern().Match(line);
            if (header.Success)
            {
                current.StartBoxList(header.Groups[1].Value == "1", isDefault: header.Groups[2].Success);
                continue;
            }

            var box = ClsnBoxPattern().Match(line);
            if (box.Success)
            {
                current.AddBox(box.Groups[1].Value == "1", box.Groups[2].Value);
                continue;
            }

            if (line.StartsWith("loopstart", StringComparison.OrdinalIgnoreCase))
            {
                current.MarkLoopStart();
                continue;
            }

            current.TryAddFrame(line);
        }

        current?.AddTo(actions);
        return new AirFile(actions);
    }

    [GeneratedRegex(@"^\[\s*begin\s+action\s+(-?\d+)\s*\]", RegexOptions.IgnoreCase)]
    private static partial Regex BeginActionPattern();

    [GeneratedRegex(@"^clsn([12])(default)?\s*:\s*\d*", RegexOptions.IgnoreCase)]
    private static partial Regex ClsnHeaderPattern();

    [GeneratedRegex(@"^clsn([12])\s*\[\s*\d+\s*\]\s*=\s*(.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex ClsnBoxPattern();

    // collects one action's lines until the next [Begin Action]
    private sealed class ActionBuilder
    {
        private readonly int _number;
        private readonly List<AirFrame> _frames = new();
        private int _loopStart;

        private List<ClsnBox> _defaultAttack = new();
        private List<ClsnBox> _defaultHurt = new();
        private List<ClsnBox>? _nextAttack;
        private List<ClsnBox>? _nextHurt;

        // where the following ClsnX[i] lines go
        private List<ClsnBox>? _attackTarget;
        private List<ClsnBox>? _hurtTarget;

        public ActionBuilder(int number) => _number = number;

        public void StartBoxList(bool attack, bool isDefault)
        {
            var list = new List<ClsnBox>();
            if (attack)
            {
                if (isDefault) _defaultAttack = list; else _nextAttack = list;
                _attackTarget = list;
            }
            else
            {
                if (isDefault) _defaultHurt = list; else _nextHurt = list;
                _hurtTarget = list;
            }
        }

        public void AddBox(bool attack, string values)
        {
            var v = MugenText.ParseFloats(values, 4, 0);
            var box = ClsnBox.FromCorners((int)v[0], (int)v[1], (int)v[2], (int)v[3]);

            // a box line without a header before it - treat it as a one-frame list
            if (attack)
                (_attackTarget ??= _nextAttack = new List<ClsnBox>()).Add(box);
            else
                (_hurtTarget ??= _nextHurt = new List<ClsnBox>()).Add(box);
        }

        public void MarkLoopStart() => _loopStart = _frames.Count;

        public void TryAddFrame(string line)
        {
            var parts = line.Split(',');
            if (parts.Length < 5)
                return;
            if (!MugenText.TryParseInt(parts[0], out int group) ||
                !MugenText.TryParseInt(parts[1], out int number) ||
                !MugenText.TryParseInt(parts[2], out int x) ||
                !MugenText.TryParseInt(parts[3], out int y) ||
                !MugenText.TryParseInt(parts[4], out int time))
                return;

            var flip = parts.Length > 5 ? parts[5].Trim().ToUpperInvariant() : "";

            _frames.Add(new AirFrame(
                group, number, x, y, time,
                FlipHorizontal: flip.Contains('H'),
                FlipVertical: flip.Contains('V'),
                AttackBoxes: _nextAttack ?? _defaultAttack,
                HurtBoxes: _nextHurt ?? _defaultHurt));

            // one-frame boxes only last for the frame they were written above
            _nextAttack = null;
            _nextHurt = null;
            _attackTarget = null;
            _hurtTarget = null;
        }

        public void AddTo(Dictionary<int, AirAction> actions)
        {
            if (_frames.Count == 0)
                return;

            int loop = _loopStart < _frames.Count ? _loopStart : 0;
            actions.TryAdd(_number, new AirAction(_number, _frames, loop));
        }
    }
}
