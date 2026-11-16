using System.Globalization;
using System.Text;
using System.Text.Json;
using CherryForge.Core.Air;
using CherryForge.Core.Characters;
using CherryForge.Core.Cmd;
using CherryForge.Core.Cns;
using CherryForge.Core.Fight;
using CherryForge.Core.Sff;

namespace CherryForge.Core.Import;

// Converts a MUGEN character into a CherryForge fighter: fighter.json plus one PNG per sprite.
//
// The result loads back into exactly the same Character model, so the converted fighter plays
// identically - the round-trip test proves it tick by tick. Standard animations and moves get
// readable names ("stand", "stand-x"); everything else keeps its MUGEN number ("anim-1000").
//
// The JSON is written by hand rather than with a serializer so it stays tidy to read and edit:
// one frame, one sprite and one hit per line.
public static class MugenImporter
{
    public static void Import(string mugenDefPath, string outputFolder, int paletteNumber = 1)
    {
        var character = MugenCharacterLoader.Load(mugenDefPath);
        if (character.Sprites is not SffSpriteSet sff)
            throw new InvalidOperationException("Only MUGEN characters can be imported.");

        Directory.CreateDirectory(Path.Combine(outputFolder, "sprites"));
        var spriteNames = ExportSprites(character, sff, outputFolder, paletteNumber);

        var json = new StringBuilder();
        json.Append("{\n");
        json.Append($"  \"{FighterJson.Format}\": \"{FighterJson.FormatName}\",\n");
        json.Append($"  \"{FighterJson.Version}\": {FighterJson.CurrentVersion},\n");
        json.Append($"  \"{FighterJson.Name}\": {Quote(character.Name)},\n");
        json.Append($"  \"{FighterJson.DisplayName}\": {Quote(character.DisplayName)},\n");
        json.Append($"  \"{FighterJson.Author}\": {Quote(character.Author)},\n");
        json.Append($"  \"{FighterJson.LocalSize}\": [{character.LocalWidth}, {character.LocalHeight}],\n");
        json.Append($"  \"{FighterJson.Stats}\": {Stats(character.Constants)},\n");
        json.Append($"  \"{FighterJson.Sprites}\": [\n{string.Join(",\n", spriteNames.Values.Select(SpriteLine))}\n  ],\n");
        json.Append($"  \"{FighterJson.Animations}\": {{\n{string.Join(",\n", character.Animations.OrderBy(a => a.Key).Select(a => Animation(a.Value, spriteNames)))}\n  }},\n");
        json.Append($"  \"{FighterJson.Moves}\": {{\n{string.Join(",\n", character.States.OrderBy(s => s.Key).Select(s => Move(s.Value)))}\n  }},\n");
        json.Append($"  \"{FighterJson.Specials}\": [\n{string.Join(",\n", character.SpecialMoves.Select(Special))}\n  ]\n");
        json.Append("}\n");

        File.WriteAllText(Path.Combine(outputFolder, NativeCharacterLoader.FileName), json.ToString());
    }

    // ---- sprites -----------------------------------------------------------------

    private sealed record ExportedSprite(string Name, string File, int AxisX, int AxisY);

    // only sprites that an animation actually uses are exported, in the order they're first used
    private static Dictionary<(int Group, int Number), ExportedSprite> ExportSprites(
        Character character, SffSpriteSet sff, string outputFolder, int paletteNumber)
    {
        var exported = new Dictionary<(int, int), ExportedSprite>();

        foreach (var frame in character.Animations.OrderBy(a => a.Key).SelectMany(a => a.Value.Frames))
        {
            var key = (frame.Group, frame.Number);
            if (exported.ContainsKey(key) || sff.File.Find(frame.Group, frame.Number) is not SffSprite sprite)
                continue;
            if (sprite.Width == 0 || sprite.Height == 0 || !TryGetRgba(sff, sprite, paletteNumber, out var rgba))
                continue;

            var name = $"spr-{frame.Group}-{frame.Number}";
            var file = $"sprites/{name}.png";
            PngWriter.Write(Path.Combine(outputFolder, file), sprite.Width, sprite.Height, rgba);
            exported[key] = new ExportedSprite(name, file, sprite.AxisX, sprite.AxisY);
        }

        return exported;
    }

    private static bool TryGetRgba(SffSpriteSet sff, SffSprite sprite, int paletteNumber, out byte[] rgba)
    {
        rgba = Array.Empty<byte>();
        byte[] indices;
        try
        {
            indices = sff.File.GetPixels(sprite);
        }
        catch (Exception e) when (e is NotSupportedException or InvalidDataException)
        {
            return false;
        }

        var palette = sff.PaletteFor(sprite, paletteNumber).Colours;
        rgba = new byte[indices.Length * 4];
        for (int i = 0; i < indices.Length; i++)
        {
            int index = indices[i];

            // colour 0 is see-through, the rest is fully solid
            if (index == 0 || index >= palette.Count)
                continue;

            rgba[i * 4] = palette[index].R;
            rgba[i * 4 + 1] = palette[index].G;
            rgba[i * 4 + 2] = palette[index].B;
            rgba[i * 4 + 3] = 255;
        }
        return true;
    }

    private static string SpriteLine(ExportedSprite s) =>
        $"    {{ \"{FighterJson.Name}\": {Quote(s.Name)}, \"{FighterJson.File}\": {Quote(s.File)}, \"{FighterJson.Axis}\": [{s.AxisX}, {s.AxisY}] }}";

    // ---- stats -------------------------------------------------------------------

    private static string Stats(CharacterConstants c)
    {
        var lines = new[]
        {
            Pair(FighterJson.Life, c.Life),
            Pair(FighterJson.Power, c.MaxPower),
            Pair(FighterJson.Attack, c.Attack),
            Pair(FighterJson.Defence, c.Defence),
            Pair(FighterJson.GroundBack, c.GroundBack),
            Pair(FighterJson.GroundFront, c.GroundFront),
            Pair(FighterJson.Height, c.Height),
            Pair(FighterJson.WalkForward, c.WalkForward),
            Pair(FighterJson.WalkBack, c.WalkBack),
            Pair(FighterJson.RunForward, c.RunForward),
            $"\"{FighterJson.RunBack}\": [{Num(c.RunBackX)}, {Num(c.RunBackY)}]",
            Pair(FighterJson.JumpUp, c.JumpY),
            Pair(FighterJson.JumpForward, c.JumpForwardX),
            Pair(FighterJson.JumpBack, c.JumpBackX),
            Pair(FighterJson.Gravity, c.Gravity),
            Pair(FighterJson.StandFriction, c.StandFriction),
            Pair(FighterJson.CrouchFriction, c.CrouchFriction)
        };
        return "{\n" + string.Join(",\n", lines.Select(l => "    " + l)) + "\n  }";
    }

    // ---- animations ----------------------------------------------------------------

    private static string Animation(AirAction action, Dictionary<(int Group, int Number), ExportedSprite> sprites)
    {
        var frames = action.Frames.Select(f => "        " + Frame(f, sprites));
        return $"    {Quote(StandardNames.AnimationName(action.Number))}: {{\n" +
               $"      \"{FighterJson.LoopStart}\": {action.LoopStart},\n" +
               $"      \"{FighterJson.Frames}\": [\n{string.Join(",\n", frames)}\n      ]\n" +
               "    }";
    }

    private static string Frame(AirFrame frame, Dictionary<(int Group, int Number), ExportedSprite> sprites)
    {
        var parts = new List<string>();

        // no sprite = an empty frame (nothing drawn)
        if (sprites.TryGetValue((frame.Group, frame.Number), out var sprite))
            parts.Add($"\"{FighterJson.Sprite}\": {Quote(sprite.Name)}");

        parts.Add(Pair(FighterJson.Ticks, frame.Time));
        if (frame.OffsetX != 0 || frame.OffsetY != 0)
            parts.Add($"\"{FighterJson.Offset}\": [{frame.OffsetX}, {frame.OffsetY}]");

        var flip = (frame.FlipHorizontal ? "H" : "") + (frame.FlipVertical ? "V" : "");
        if (flip.Length > 0)
            parts.Add($"\"{FighterJson.Flip}\": {Quote(flip)}");

        if (frame.HurtBoxes.Count > 0)
            parts.Add($"\"{FighterJson.Hurt}\": {BoxList(frame.HurtBoxes)}");
        if (frame.AttackBoxes.Count > 0)
            parts.Add($"\"{FighterJson.Hit}\": {BoxList(frame.AttackBoxes)}");

        return "{ " + string.Join(", ", parts) + " }";
    }

    private static string BoxList(IReadOnlyList<ClsnBox> boxes) =>
        "[" + string.Join(", ", boxes.Select(b => $"[{b.Left}, {b.Top}, {b.Right}, {b.Bottom}]")) + "]";

    // ---- moves -------------------------------------------------------------------

    private static string Move(StateDefinition state)
    {
        var fields = new List<string>();
        if (state.Anim is int anim)
            fields.Add($"\"{FighterJson.Animation}\": {Quote(StandardNames.AnimationName(anim))}");
        fields.Add($"\"{FighterJson.Stance}\": {Quote(FighterJson.StanceWord(state.Type))}");
        fields.Add($"\"{FighterJson.Physics}\": {Quote(FighterJson.StanceWord(state.Physics))}");
        if (state.VelSetX != null || state.VelSetY != null)
            fields.Add($"\"{FighterJson.Velocity}\": [{Optional(state.VelSetX)}, {Optional(state.VelSetY)}]");
        if (state.PowerAdd != 0)
            fields.Add(Pair(FighterJson.Power, state.PowerAdd));
        if (state.HitDefs.Count > 0)
            fields.Add($"\"{FighterJson.Hits}\": [\n{string.Join(",\n", state.HitDefs.Select(h => "        " + Hit(h)))}\n      ]");
        if (state.Steps.Count > 0)
            fields.Add($"\"{FighterJson.Steps}\": [\n{string.Join(",\n", state.Steps.Select(s => "        " + Step(s)))}\n      ]");

        return $"    {Quote(StandardNames.MoveName(state.Number))}: {{\n" +
               string.Join(",\n", fields.Select(f => "      " + f)) + "\n    }";
    }

    private static string Hit(HitDefinition h)
    {
        var parts = new[]
        {
            Pair(FighterJson.Frame, h.ActivationElement),
            Pair(FighterJson.Damage, h.Damage),
            Pair(FighterJson.Chip, h.GuardDamage),
            $"\"{FighterJson.Guard}\": {Quote(h.GuardFlag)}",
            $"\"{FighterJson.CanHit}\": {Quote(h.HitFlag)}",
            $"\"{FighterJson.Pause}\": [{h.AttackerPause}, {h.DefenderPause}]",
            $"\"{FighterJson.Height}\": {Quote(h.GroundType.ToString().ToLowerInvariant())}",
            $"\"{FighterJson.Strength}\": {Quote(h.AnimType.ToString().ToLowerInvariant())}",
            Pair(FighterJson.HitTime, h.GroundHitTime),
            Pair(FighterJson.SlideTime, h.GroundSlideTime),
            $"\"{FighterJson.GroundVelocity}\": [{Num(h.GroundVelocityX)}, {Num(h.GroundVelocityY)}]",
            $"\"{FighterJson.AirVelocity}\": [{Num(h.AirVelocityX)}, {Num(h.AirVelocityY)}]",
            $"\"{FighterJson.Knockdown}\": {(h.Fall ? "true" : "false")}"
        };
        return "{ " + string.Join(", ", parts) + " }";
    }

    private static string Step(AnimElemStep step)
    {
        var key = step.Kind == AnimElemStepKind.PosAdd ? FighterJson.Move : FighterJson.Velocity;
        return $"{{ \"{FighterJson.Frame}\": {step.Element}, \"{key}\": [{Optional(step.X)}, {Optional(step.Y)}] }}";
    }

    // ---- specials ----------------------------------------------------------------

    private static string Special(SpecialMove move)
    {
        var inputs = move.Commands.Select(c =>
            $"{{ \"{FighterJson.Command}\": {Quote(CommandText(c))}, \"{FighterJson.Time}\": {c.TimeLimit} }}");

        return $"    {{ \"{FighterJson.Name}\": {Quote(move.CommandName)}, " +
               $"\"{FighterJson.Move}\": {Quote(StandardNames.MoveName(move.StateNumber))}, " +
               $"\"{FighterJson.Power}\": {move.RequiredPower}, " +
               $"\"{FighterJson.Air}\": {(move.InAir ? "true" : "false")}, " +
               $"\"{FighterJson.Inputs}\": [{string.Join(", ", inputs)}] }}";
    }

    // turns the parsed steps back into CMD-style text: "D, DF, F, x"
    private static string CommandText(CommandDefinition command) =>
        string.Join(", ", command.Steps.Select(s => s.Direction != 0 ? DirectionName(s.Direction) : ButtonNames(s.Buttons)));

    private static string DirectionName(int direction) => direction switch
    {
        1 => "DB",
        2 => "D",
        3 => "DF",
        4 => "B",
        6 => "F",
        7 => "UB",
        8 => "U",
        9 => "UF",
        _ => ""
    };

    private static string ButtonNames(InputButtons buttons)
    {
        var names = new List<string>();
        if ((buttons & InputButtons.A) != 0) names.Add("a");
        if ((buttons & InputButtons.B) != 0) names.Add("b");
        if ((buttons & InputButtons.C) != 0) names.Add("c");
        if ((buttons & InputButtons.X) != 0) names.Add("x");
        if ((buttons & InputButtons.Y) != 0) names.Add("y");
        if ((buttons & InputButtons.Z) != 0) names.Add("z");
        if ((buttons & InputButtons.Start) != 0) names.Add("s");
        return string.Join("+", names);
    }

    // ---- formatting ----------------------------------------------------------------

    private static string Quote(string text) => JsonSerializer.Serialize(text);

    private static string Pair(string key, int value) => $"\"{key}\": {value}";

    private static string Pair(string key, float value) => $"\"{key}\": {Num(value)}";

    // "R" writes the shortest text that reads back to exactly the same float
    private static string Num(float value) => value.ToString("R", CultureInfo.InvariantCulture);

    private static string Optional(float? value) => value is float v ? Num(v) : "null";
}
