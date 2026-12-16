using System.Text.Json;
using CherryForge.Core.Air;
using CherryForge.Core.Cmd;
using CherryForge.Core.Cns;

namespace CherryForge.Core.Characters;

// Loads a CherryForge fighter: fighter.json plus a folder of PNG frames.
// The layout is described in the README ("The fighter.json format") and FighterJson names every key.
public static class NativeCharacterLoader
{
    public const string FileName = "fighter.json";

    public static Character Load(string jsonPath)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(jsonPath))!;
        using var document = JsonDocument.Parse(File.ReadAllText(jsonPath), new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });
        var root = document.RootElement;

        var sprites = ReadSprites(root, folder, out var spriteNumbers);
        var animationNumbers = NumberNames(root, FighterJson.Animations, StandardNames.Animations, "anim", StandardNames.FirstFreeAnimation);
        var moveNumbers = NumberNames(root, FighterJson.Moves, StandardNames.Moves, "move", StandardNames.FirstFreeMove);
        var size = Json.Floats(root, FighterJson.LocalSize, 2, float.NaN);
        var name = Json.Text(root, FighterJson.Name, Path.GetFileName(folder));

        return new Character
        {
            Name = name,
            DisplayName = Json.Text(root, FighterJson.DisplayName, name),
            Author = Json.Text(root, FighterJson.Author, ""),
            Id = Path.GetFileName(folder),
            Profile = ReadProfile(root, folder, Json.Text(root, FighterJson.DisplayName, name)),
            LocalWidth = float.IsNaN(size[0]) ? 320 : (int)size[0],
            LocalHeight = float.IsNaN(size[1]) ? 240 : (int)size[1],
            Constants = ReadStats(root),
            Animations = ReadAnimations(root, animationNumbers, spriteNumbers),
            States = ReadMoves(root, moveNumbers, animationNumbers),
            SpecialMoves = ReadSpecials(root, moveNumbers),
            Combos = ReadCombos(root),
            Sprites = new ImageSpriteSet(sprites)
        };
    }

    // "profile": { "forgeName": "TEMPER", "realName": "Kade Vorhal", "style": "...", "bio": "...", "portrait": "portrait.png" }
    private static FighterProfile ReadProfile(JsonElement root, string folder, string displayName)
    {
        if (!root.TryGetProperty(FighterJson.Profile, out var profile) || profile.ValueKind != JsonValueKind.Object)
            return FighterProfile.From(displayName);

        var portrait = Json.Text(profile, "portrait", "");
        return new FighterProfile(
            Json.Text(profile, "forgeName", displayName.ToUpperInvariant()),
            Json.Text(profile, "realName", ""),
            Json.Text(profile, "style", ""),
            Json.Text(profile, "bio", ""),
            portrait.Length > 0 ? Path.GetFullPath(Path.Combine(folder, portrait)) : "",
            Json.Bool(profile, "npc", false));
    }

    // ---- sprites -----------------------------------------------------------------

    private static List<ImageSprite> ReadSprites(JsonElement root, string folder, out Dictionary<string, int> numbers)
    {
        var sprites = new List<ImageSprite>();
        numbers = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var sprite in Json.Array(root, FighterJson.Sprites))
        {
            var axis = Json.Floats(sprite, FighterJson.Axis, 2, 0);
            var file = Path.Combine(folder, Json.Text(sprite, FighterJson.File, ""));
            numbers[Json.Text(sprite, FighterJson.Name, "")] = sprites.Count;
            sprites.Add(new ImageSprite(file, (int)axis[0], (int)axis[1]));
        }

        return sprites;
    }

    // ---- names to numbers ------------------------------------------------------------

    // standard names keep their MUGEN number, "anim-1000" style names keep theirs,
    // anything else is numbered from `firstFree` up in the order it appears
    private static Dictionary<string, int> NumberNames(JsonElement root, string section,
        IReadOnlyDictionary<string, int> standard, string prefix, int firstFree)
    {
        var numbers = new Dictionary<string, int>(StringComparer.Ordinal);
        int next = firstFree;

        if (!root.TryGetProperty(section, out var items) || items.ValueKind != JsonValueKind.Object)
            return numbers;

        foreach (var item in items.EnumerateObject())
        {
            if (standard.TryGetValue(item.Name, out int known))
                numbers[item.Name] = known;
            else if (StandardNames.NumberIn(item.Name, prefix) is int numbered)
                numbers[item.Name] = numbered;
            else
                numbers[item.Name] = next++;
        }

        return numbers;
    }

    // a name used in a reference (a move's animation, a special's move) that isn't defined in the file
    private static int NumberFor(string name, Dictionary<string, int> numbers,
        IReadOnlyDictionary<string, int> standard, string prefix)
    {
        if (numbers.TryGetValue(name, out int number))
            return number;
        if (standard.TryGetValue(name, out number))
            return number;
        return StandardNames.NumberIn(name, prefix)
            ?? throw new InvalidDataException($"\"{name}\" is used but never defined in {FileName}.");
    }

    // ---- stats -------------------------------------------------------------------

    private static CharacterConstants ReadStats(JsonElement root)
    {
        var d = new CharacterConstants();
        if (!root.TryGetProperty(FighterJson.Stats, out var stats))
            return d;

        var runBack = Json.Floats(stats, FighterJson.RunBack, 2, float.NaN);

        return new CharacterConstants
        {
            Life = (int)Json.Float(stats, FighterJson.Life, d.Life),
            MaxPower = (int)Json.Float(stats, FighterJson.Power, d.MaxPower),
            Attack = (int)Json.Float(stats, FighterJson.Attack, d.Attack),
            Defence = Math.Max(1, (int)Json.Float(stats, FighterJson.Defence, d.Defence)),
            GroundBack = Json.Float(stats, FighterJson.GroundBack, d.GroundBack),
            GroundFront = Json.Float(stats, FighterJson.GroundFront, d.GroundFront),
            Height = Json.Float(stats, FighterJson.Height, d.Height),
            WalkForward = Json.Float(stats, FighterJson.WalkForward, d.WalkForward),
            WalkBack = Json.Float(stats, FighterJson.WalkBack, d.WalkBack),
            RunForward = Json.Float(stats, FighterJson.RunForward, d.RunForward),
            RunBackX = float.IsNaN(runBack[0]) ? d.RunBackX : runBack[0],
            RunBackY = float.IsNaN(runBack[1]) ? d.RunBackY : runBack[1],
            JumpY = Json.Float(stats, FighterJson.JumpUp, d.JumpY),
            JumpForwardX = Json.Float(stats, FighterJson.JumpForward, d.JumpForwardX),
            JumpBackX = Json.Float(stats, FighterJson.JumpBack, d.JumpBackX),
            Gravity = Json.Float(stats, FighterJson.Gravity, d.Gravity),
            StandFriction = Json.Float(stats, FighterJson.StandFriction, d.StandFriction),
            CrouchFriction = Json.Float(stats, FighterJson.CrouchFriction, d.CrouchFriction)
        };
    }

    // ---- animations ----------------------------------------------------------------

    private static Dictionary<int, AirAction> ReadAnimations(JsonElement root,
        Dictionary<string, int> animationNumbers, Dictionary<string, int> spriteNumbers)
    {
        var animations = new Dictionary<int, AirAction>();
        if (!root.TryGetProperty(FighterJson.Animations, out var items))
            return animations;

        foreach (var item in items.EnumerateObject())
        {
            int number = animationNumbers[item.Name];

            // boxes on the animation itself apply to every frame that doesn't list its own
            var defaultHurt = Boxes(item.Value, FighterJson.Hurt);
            var defaultHit = Boxes(item.Value, FighterJson.Hit);

            var frames = new List<AirFrame>();
            foreach (var frame in Json.Array(item.Value, FighterJson.Frames))
            {
                var spriteName = Json.Text(frame, FighterJson.Sprite, "");
                int sprite = spriteName.Length == 0 ? -1
                    : spriteNumbers.TryGetValue(spriteName, out int found) ? found
                    : throw new InvalidDataException($"Animation \"{item.Name}\" uses sprite \"{spriteName}\", which isn't in the sprites list.");

                // the gore-off version of this frame, if it has one
                var cleanName = Json.Text(frame, FighterJson.Clean, "");
                int clean = cleanName.Length == 0 ? -1
                    : spriteNumbers.TryGetValue(cleanName, out int cleanFound) ? cleanFound
                    : throw new InvalidDataException($"Animation \"{item.Name}\" uses clean sprite \"{cleanName}\", which isn't in the sprites list.");

                var offset = Json.Floats(frame, FighterJson.Offset, 2, 0);
                var flip = Json.Text(frame, FighterJson.Flip, "").ToUpperInvariant();

                frames.Add(new AirFrame(
                    // group -1 = an empty frame, nothing drawn
                    sprite < 0 ? -1 : 0, Math.Max(sprite, 0),
                    (int)offset[0], (int)offset[1],
                    (int)Json.Float(frame, FighterJson.Ticks, 1),
                    flip.Contains('H'), flip.Contains('V'),
                    frame.TryGetProperty(FighterJson.Hit, out _) ? Boxes(frame, FighterJson.Hit) : defaultHit,
                    frame.TryGetProperty(FighterJson.Hurt, out _) ? Boxes(frame, FighterJson.Hurt) : defaultHurt)
                {
                    CleanSprite = clean
                });
            }

            if (frames.Count == 0)
                continue;

            int loopStart = (int)Json.Float(item.Value, FighterJson.LoopStart, 0);
            animations[number] = new AirAction(number, frames, loopStart < frames.Count ? loopStart : 0) { Name = item.Name };
        }

        return animations;
    }

    private static List<ClsnBox> Boxes(JsonElement element, string property)
    {
        var boxes = new List<ClsnBox>();
        foreach (var box in Json.Array(element, property))
        {
            var v = box.EnumerateArray().Select(n => n.GetInt32()).ToArray();
            if (v.Length == 4)
                boxes.Add(ClsnBox.FromCorners(v[0], v[1], v[2], v[3]));
        }
        return boxes;
    }

    // ---- moves -------------------------------------------------------------------

    private static Dictionary<int, StateDefinition> ReadMoves(JsonElement root,
        Dictionary<string, int> moveNumbers, Dictionary<string, int> animationNumbers)
    {
        var states = new Dictionary<int, StateDefinition>();
        if (!root.TryGetProperty(FighterJson.Moves, out var items))
            return states;

        foreach (var item in items.EnumerateObject())
        {
            int number = moveNumbers[item.Name];
            var move = item.Value;
            var animation = Json.Text(move, FighterJson.Animation, "");
            var velocity = Json.OptionalFloats(move, FighterJson.Velocity);

            states[number] = new StateDefinition
            {
                Number = number,
                Name = item.Name,
                Type = FighterJson.StanceLetter(Json.Text(move, FighterJson.Stance, "stand")),
                Physics = FighterJson.StanceLetter(Json.Text(move, FighterJson.Physics, "none")),
                Anim = animation.Length == 0 ? null : NumberFor(animation, animationNumbers, StandardNames.Animations, "anim"),
                VelSetX = velocity?[0],
                VelSetY = velocity?[1],
                PowerAdd = (int)Json.Float(move, FighterJson.Power, 0),
                HitDefs = Json.Array(move, FighterJson.Hits).Select(ReadHit).OrderBy(h => h.ActivationElement).ToList(),
                Steps = Json.Array(move, FighterJson.Steps).SelectMany(ReadSteps).ToList(),
                SuperPause = (int)Json.Float(move, FighterJson.SuperPause, 0),
                Buff = ReadBuff(move),
                Counter = ReadCounter(move, item.Name, moveNumbers),
                Finish = ReadFinish(move),
                Grab = ReadGrab(move),
                Projectile = ReadProjectile(move, animationNumbers),
                Armour = ReadArmour(move),
                Cinematic = ReadCinematic(move, animationNumbers)
            };
        }

        return states;
    }

    // "buff": { "ticks": 360, "speed": 120, "damage": 115, "defence": 100 }
    private static BuffDefinition? ReadBuff(JsonElement move)
    {
        if (!move.TryGetProperty(FighterJson.Buff, out var buff) || buff.ValueKind != JsonValueKind.Object)
            return null;

        return new BuffDefinition(
            (int)Json.Float(buff, FighterJson.Ticks, 300),
            (int)Json.Float(buff, FighterJson.Speed, 100),
            (int)Json.Float(buff, FighterJson.Damage, 100),
            (int)Json.Float(buff, FighterJson.Defence, 100));
    }

    // "counter": { "frames": [2, 3], "move": "redline-strike" }
    private static CounterDefinition? ReadCounter(JsonElement move, string moveName, Dictionary<string, int> moveNumbers)
    {
        if (!move.TryGetProperty(FighterJson.Counter, out var counter) || counter.ValueKind != JsonValueKind.Object)
            return null;

        var frames = Json.Floats(counter, FighterJson.Frames, 2, 1);
        var strike = Json.Text(counter, FighterJson.Move, "");
        if (strike.Length == 0)
            throw new InvalidDataException($"The counter on \"{moveName}\" needs a \"move\" to counter with.");

        return new CounterDefinition((int)frames[0], (int)frames[1],
            NumberFor(strike, moveNumbers, StandardNames.Moves, "move"));
    }

    // "finish": { "frame": 2, "effect": "shatter", "range": 200 }
    private static FinishDefinition? ReadFinish(JsonElement move)
    {
        if (!move.TryGetProperty(FighterJson.Finish, out var finish) || finish.ValueKind != JsonValueKind.Object)
            return null;

        return new FinishDefinition(
            (int)Json.Float(finish, FighterJson.Frame, 1),
            Json.Text(finish, FighterJson.Effect, "burn"),
            (int)Json.Float(finish, FighterJson.Range, 60));
    }

    // "grab": { "frame": 2, "range": 260, "damage": 110, "velocity": [-24, -30], "behind": false }
    private static GrabDefinition? ReadGrab(JsonElement move)
    {
        if (!move.TryGetProperty(FighterJson.Grab, out var grab) || grab.ValueKind != JsonValueKind.Object)
            return null;

        var velocity = Json.OptionalFloats(grab, FighterJson.Velocity);
        return new GrabDefinition(
            (int)Json.Float(grab, FighterJson.Frame, 1),
            (int)Json.Float(grab, FighterJson.Range, 240),
            (int)Json.Float(grab, FighterJson.Damage, 100),
            velocity is { Length: > 0 } ? velocity[0] ?? -16 : -16,
            velocity is { Length: > 1 } ? velocity[1] ?? -24 : -24,
            Json.Bool(grab, FighterJson.Behind, false),
            Json.Bool(grab, FighterJson.Escape, true));
    }

    // "armour": { "frames": [1, 3], "hits": 1 }
    private static ArmourDefinition? ReadArmour(JsonElement move)
    {
        if (!move.TryGetProperty(FighterJson.Armour, out var armour) || armour.ValueKind != JsonValueKind.Object)
            return null;

        var frames = Json.Floats(armour, FighterJson.Frames, 2, 1);
        return new ArmourDefinition((int)frames[0], (int)frames[1], (int)Json.Float(armour, FighterJson.Hits, 1));
    }

    // "projectile": { "frame": 3, "animation": "stun-round", "offset": [150, -250], "velocity": [18, 0],
    //                 "life": 90, "hit": { "damage": 40, ... } }
    private static ProjectileDefinition? ReadProjectile(JsonElement move, Dictionary<string, int> animationNumbers)
    {
        if (!move.TryGetProperty(FighterJson.Projectile, out var shot) || shot.ValueKind != JsonValueKind.Object)
            return null;

        var offset = Json.Floats(shot, FighterJson.Offset, 2, 0);
        var velocity = Json.Floats(shot, FighterJson.Velocity, 2, 0);
        var hit = shot.TryGetProperty(FighterJson.Hit, out var h) ? ReadHit(h) : new HitDefinition();

        var animation = Json.Text(shot, FighterJson.Animation, "");
        EnergyLook? energy = null;
        if (shot.TryGetProperty(FighterJson.Energy, out var e) && e.ValueKind == JsonValueKind.Object)
        {
            var colour = Json.Floats(e, FighterJson.Colour, 3, 255);
            var gather = Json.Floats(e, FighterJson.Gather, 2, float.NaN);
            energy = new EnergyLook((byte)Math.Clamp(colour[0], 0, 255), (byte)Math.Clamp(colour[1], 0, 255),
                (byte)Math.Clamp(colour[2], 0, 255), Json.Float(e, FighterJson.Size, 30),
                Json.Text(e, FighterJson.Kind, "orb").ToLowerInvariant())
            {
                Gather = float.IsNaN(gather[0]) ? null : gather
            };
        }
        var box = Json.Floats(shot, FighterJson.Box, 4, float.NaN);

        return new ProjectileDefinition(
            (int)Json.Float(shot, FighterJson.Frame, 1),
            animation.Length == 0 ? -1 : NumberFor(animation, animationNumbers, StandardNames.Animations, "anim"),
            offset[0], offset[1], velocity[0], velocity[1],
            (int)Json.Float(shot, FighterJson.Life, 120),
            hit)
        {
            Energy = energy,
            Box = float.IsNaN(box[0]) ? null : box,
            Hits = Math.Max(1, (int)Json.Float(shot, FighterJson.Hits, 1)),
            Every = Math.Max(1, (int)Json.Float(shot, FighterJson.Every, 6))
        };
    }

    // "cinematic": { "launch": [-12, -14], "beats": [ { "ticks": 18, "attacker": "heavy-punch",
    //     "victim": "hit-high-hard", "gap": 70, "damage": 40, "fx": ["flash", "shake"], "zoom": 1.4 }, ... ] }
    private static CinematicDefinition? ReadCinematic(JsonElement move, Dictionary<string, int> animationNumbers)
    {
        if (!move.TryGetProperty(FighterJson.Cinematic, out var c) || c.ValueKind != JsonValueKind.Object)
            return null;

        int Anim(JsonElement beat, string key)
        {
            var name = Json.Text(beat, key, "");
            return name.Length == 0 ? -1 : NumberFor(name, animationNumbers, StandardNames.Animations, "anim");
        }

        var beats = Json.Array(c, FighterJson.Beats).Select(beat => new CinematicBeat(
            Math.Max(1, (int)Json.Float(beat, FighterJson.Ticks, 10)),
            Anim(beat, FighterJson.Attacker),
            Anim(beat, FighterJson.Victim),
            Json.Float(beat, FighterJson.Gap, 0),
            Json.Float(beat, FighterJson.Lift, 0),
            Json.Float(beat, FighterJson.AttackerLift, 0),
            Math.Max(1, (int)Json.Float(beat, FighterJson.Glide, 4)),
            (int)Json.Float(beat, FighterJson.Damage, 0),
            Json.Array(beat, FighterJson.Fx).Select(f => (f.GetString() ?? "").ToLowerInvariant()).Where(f => f.Length > 0).ToList(),
            Json.Float(beat, FighterJson.Zoom, 1))).ToList();
        if (beats.Count == 0)
            return null;

        var launch = Json.Floats(c, FighterJson.Launch, 2, float.NaN);
        return new CinematicDefinition(beats)
        {
            LaunchX = float.IsNaN(launch[0]) ? -10 : launch[0],
            LaunchY = float.IsNaN(launch[1]) ? -12 : launch[1]
        };
    }

    private static HitDefinition ReadHit(JsonElement hit)
    {
        var pause = Json.Floats(hit, FighterJson.Pause, 2, 0);
        var ground = Json.Floats(hit, FighterJson.GroundVelocity, 2, 0);
        var air = Json.Floats(hit, FighterJson.AirVelocity, 2, 0);

        return new HitDefinition
        {
            ActivationElement = (int)Json.Float(hit, FighterJson.Frame, 1),
            Damage = (int)Json.Float(hit, FighterJson.Damage, 0),
            GuardDamage = (int)Json.Float(hit, FighterJson.Chip, 0),
            GuardFlag = Json.Text(hit, FighterJson.Guard, "MA").ToUpperInvariant(),
            HitFlag = Json.Text(hit, FighterJson.CanHit, "MAF").ToUpperInvariant(),
            AttackerPause = (int)pause[0],
            DefenderPause = (int)pause[1],
            GroundType = Json.Text(hit, FighterJson.Height, "high").ToLowerInvariant() switch
            {
                "low" => HitHeight.Low,
                "trip" => HitHeight.Trip,
                _ => HitHeight.High
            },
            AnimType = Json.Text(hit, FighterJson.Strength, "light").ToLowerInvariant() switch
            {
                "medium" => HitStrength.Medium,
                "hard" => HitStrength.Hard,
                "up" => HitStrength.Up,
                _ => HitStrength.Light
            },
            GroundHitTime = Math.Max(1, (int)Json.Float(hit, FighterJson.HitTime, 12)),
            GroundSlideTime = (int)Json.Float(hit, FighterJson.SlideTime, 0),
            GroundVelocityX = ground[0],
            GroundVelocityY = ground[1],
            AirVelocityX = air[0],
            AirVelocityY = air[1],
            Fall = Json.Bool(hit, FighterJson.Knockdown, false),
            WallBounce = Json.Bool(hit, FighterJson.WallBounce, false)
        };
    }

    // a step can move the fighter ("move": [x, y]) and/or set its speed ("velocity": [x, y]) on a frame
    private static IEnumerable<AnimElemStep> ReadSteps(JsonElement step)
    {
        int frame = (int)Json.Float(step, FighterJson.Frame, 1);

        if (Json.OptionalFloats(step, FighterJson.Move) is float?[] move)
            yield return new AnimElemStep(frame, AnimElemStepKind.PosAdd, move[0], move[1]);
        if (Json.OptionalFloats(step, FighterJson.Velocity) is float?[] velocity)
            yield return new AnimElemStep(frame, AnimElemStepKind.VelSet, velocity[0], velocity[1]);
    }

    // ---- specials ----------------------------------------------------------------

    // "combos": [ { "name": "Bread and butter", "steps": ["crouch-a", "Breaker"], "note": "..." } ]
    private static List<ComboDefinition> ReadCombos(JsonElement root) =>
        Json.Array(root, FighterJson.Combos)
            .Select(combo => new ComboDefinition(
                Json.Text(combo, FighterJson.Name, ""),
                Json.Array(combo, FighterJson.Steps).Select(step => step.GetString() ?? "").Where(s => s.Length > 0).ToList(),
                Json.Text(combo, FighterJson.Note, "")))
            .Where(combo => combo.Steps.Count > 0)
            .ToList();

    private static List<SpecialMove> ReadSpecials(JsonElement root, Dictionary<string, int> moveNumbers)
    {
        var specials = new List<SpecialMove>();

        foreach (var special in Json.Array(root, FighterJson.Specials))
        {
            var name = Json.Text(special, FighterJson.Name, "");
            var move = Json.Text(special, FighterJson.Move, "");

            var commands = Json.Array(special, FighterJson.Inputs)
                .Select(input => CommandDefinition.Parse(
                    name,
                    Json.Text(input, FighterJson.Command, ""),
                    (int)Json.Float(input, FighterJson.Time, 15)))
                .Where(c => c.HasMotion || c.UsesForge)
                .ToList();

            if (commands.Count == 0)
                continue;

            specials.Add(new SpecialMove(
                NumberFor(move, moveNumbers, StandardNames.Moves, "move"),
                name,
                commands,
                (int)Json.Float(special, FighterJson.Power, 0),
                Json.Bool(special, FighterJson.Air, false))
            {
                IsMeltdown = Json.Bool(special, FighterJson.Meltdown, false),
                IsEnhanced = Json.Bool(special, FighterJson.Enhanced, false),
                RequiredKi = (int)Json.Float(special, FighterJson.Ki, 0),
                Note = Json.Text(special, FighterJson.Note, "")
            });
        }

        return specials;
    }
}
