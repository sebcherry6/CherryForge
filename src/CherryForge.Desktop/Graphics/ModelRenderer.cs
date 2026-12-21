using System.Runtime.CompilerServices;
using CherryForge.Core.Fight;
using CherryForge.Core.Stages;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// Fighters drawn as 3D models (content/fighters/<id>/model/fighter.cfm) standing in the arena's 3D scene,
// instead of as sprites. The fight doesn't know or care: it still runs on its 2D boxes, and this reads where
// each fighter is and which animation they're in, then poses the model to match - the same camera as the
// arena's scene, so the model's feet land exactly where the sprite's would.
//
// The fight's animations are short and snappy and often sit on their last frame until something happens
// (a jump until they land, a hit until the stun wears off); the clips are real people moving at real speed.
// So each kind of animation has its own rule for which moment of its clip to show (see Timing), all of them
// running on the fighter's own clock so hit stop and super freezes freeze the model too.
public sealed class ModelRenderer : IDisposable
{
    private readonly GraphicsDevice _device;
    private readonly string _fightersFolder;
    private readonly SkinnedEffect _effect;
    private readonly Texture2D _white;
    private readonly Dictionary<string, FighterModel?> _models = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConditionalWeakTable<Fighter, State> _states = new();

    // the floor shadow: drawn once per pixel (the stencil stops overlapping bits doubling up), not written to depth
    private static readonly DepthStencilState ShadowState = new()
    {
        DepthBufferEnable = true,
        DepthBufferWriteEnable = false,
        StencilEnable = true,
        StencilFunction = CompareFunction.Equal,
        ReferenceStencil = 0,
        StencilPass = StencilOperation.Increment
    };

    // ticks to ease from one animation into the next, and quicker into a hit so blows snap the head back
    private const int BlendTicks = 6;
    private const int HitBlendTicks = 2;
    // ticks to swing round when the fighter turns
    private const int TurnTicks = 6;

    // How fast a clip may be played to keep up with the fight. Nothing goes over twice (or under half) its
    // real speed - whatever doesn't fit is cut and the blend into the next animation covers it - except getting
    // into things (crouching, springing off the floor, getting up), which have to be finished in time.
    private const float Fastest = 2f, Slowest = 0.5f;
    private const float LeadFastest = 4f;
    private const float LandFastest = 3f;
    // the guard loop slowed down to a steady stance rather than a bounce
    private const float GuardPace = 0.5f;
    // while a blow's hitbox is out the fist stays out, just drifting on
    private const float ActiveDrift = 0.3f;

    // which rule turns the fight's time into a moment of the clip
    private enum Timing
    {
        Loop,       // stances, walks, the run: round and round (a walk by the ground it really covers)
        Guard,      // blocking: the guard loop, slowed down
        Air,        // a jump: the clip's time off the floor spread over the real flight, takeoff to landing
        Fall,       // knocked down: upright to flat on their back over the flight down to the floor
        Bounce,     // hitting the floor: the fall carries on from the moment they're flat
        Lie,        // down: the end of the fall, held
        Lead,       // getting into something (jump-start, crouching, getting up): finished as the fight's is
        Land,       // touching down: the jump's own landing, from the moment its feet met the floor
        Strike,     // a blow or a projectile: the fist (foot, blast) all the way out on the tick it lands
        Reaction    // everything else (hits, throws, intros): from where it starts moving, at its own pace
    }

    // what to show for an animation the model hasn't got - followed until one turns up
    private static readonly Dictionary<string, string> Nearest = new(StringComparer.OrdinalIgnoreCase)
    {
        ["turn"] = "stand", ["crouch-turn"] = "crouch", ["stand-to-crouch"] = "crouch", ["crouch-to-stand"] = "stand",
        ["walk-back"] = "walk-forward", ["run"] = "walk-forward", ["hop-back"] = "jump-back",
        ["jump-start"] = "crouch", ["jump-forward"] = "jump-up", ["jump-back"] = "jump-up", ["land"] = "crouch",
        ["guard-crouch"] = "guard-stand", ["guard-air"] = "guard-stand", ["guard-hit-stand"] = "guard-stand",
        ["guard-hit-crouch"] = "guard-crouch", ["guard-hit-air"] = "guard-air",
        ["hit-high-medium"] = "hit-high-light", ["hit-high-hard"] = "hit-high-medium",
        ["hit-low-light"] = "hit-high-light", ["hit-low-medium"] = "hit-low-light", ["hit-low-hard"] = "hit-high-hard",
        ["hit-crouch-light"] = "hit-low-light", ["hit-crouch-medium"] = "hit-low-medium", ["hit-crouch-hard"] = "hit-low-hard",
        ["fall"] = "hit-high-hard", ["bounce"] = "fall", ["lie-down"] = "fall", ["get-up"] = "stand",
        ["dazed"] = "hit-high-light", ["thrown"] = "hit-high-hard", ["intro"] = "taunt", ["taunt"] = "win",
        ["win"] = "stand", ["lose-time-over"] = "stand", ["charge"] = "stand",
        ["crouch-jab"] = "crouch-punch", ["crouch-punch"] = "jab", ["crouch-light-kick"] = "crouch-kick",
        ["crouch-kick"] = "sweep", ["air-punch"] = "air-kick", ["air-medium-punch"] = "air-punch",
        ["air-heavy-punch"] = "air-punch", ["air-medium-kick"] = "air-kick", ["air-heavy-kick"] = "air-kick",
        ["air-kick"] = "front-kick", ["throw"] = "heavy-punch"
    };

    // everything that's per fighter: the pose being shown, what it's easing from, and the fighter's clock
    private sealed class State
    {
        public string Name = "";
        public Timing Timing;
        public FighterModel.Clip? Clip;
        public long LastTick = -1;

        // the fight as it was last time: lets us count only the ticks the fighter really lived through
        public FighterState FightState;
        public int StateTime;
        public float LastX;

        // fight ticks since this animation started, and since it reached a frame that holds forever
        public int AnimClock;
        public int HoldTicks;

        // easing from the old pose
        public long BlendStart;
        public int Blend = BlendTicks;

        // a walk's place in its stride; where a landing picks its clip up
        public float Stride;
        public float LandFrom;

        // in the air: ticks flown, how far through the flight (0 takeoff, 1 landing), and the fall's pull
        public int Flight;
        public float FlightProgress;
        public float Gravity;
        public float VelY;
        public bool WasAirborne;

        public float Yaw;
        public bool Turned;
        public float Scale;
        public Vector3[] Positions = Array.Empty<Vector3>();
        public Quaternion[] Rotations = Array.Empty<Quaternion>();
        public Vector3[] FromPositions = Array.Empty<Vector3>();
        public Quaternion[] FromRotations = Array.Empty<Quaternion>();
        public Vector3[] Target = Array.Empty<Vector3>();
        public Quaternion[] TargetRotations = Array.Empty<Quaternion>();
        public Matrix[] Worlds = Array.Empty<Matrix>();
        public Matrix[] Skin = Array.Empty<Matrix>();
    }

    public ModelRenderer(GraphicsDevice device, string fightersFolder)
    {
        _device = device;
        _fightersFolder = fightersFolder;
        _effect = new SkinnedEffect(device)
        {
            WeightsPerVertex = 4,
            PreferPerPixelLighting = true,
            SpecularPower = 24
        };
        _white = new Texture2D(device, 1, 1);
        _white.SetData(new[] { Color.White });
    }

    // 3D models on (F6 in a fight flips it, to compare with the sprites)
    public bool Enabled { get; set; } = true;

    // drawn as a model rather than a sprite?
    public bool Draws(Fighter fighter) => Enabled && ModelFor(fighter) != null;

    // loads the fighter's model ahead of time (the fight screen does this before the first frame)
    public void Preload(Fighter fighter) => ModelFor(fighter);

    private FighterModel? ModelFor(Fighter fighter)
    {
        var id = fighter.Character.Id;
        if (!_models.TryGetValue(id, out var model))
        {
            model = FighterModel.Load(_device, Path.Combine(_fightersFolder, id, "model", "fighter.cfm"));
            _models[id] = model;
        }
        return model;
    }

    public void Draw(Fighter fighter, StageDefinition stage, ArenaDefinition? arena, float cameraX, float cameraY, long tick,
        Color? tint = null, float squash = 1f)
    {
        if (!Pose(fighter, tick, out var model, out var state))
            return;
        Begin(stage, arena, cameraX, cameraY, tick);
        _effect.World = WorldOf(fighter, stage, state, squash, tick);
        _effect.SetBoneTransforms(state.Skin);
        _effect.Alpha = 1f;
        _effect.EmissiveColor = Vector3.Zero;
        _effect.SpecularColor = new Vector3(0.18f);
        var shade = (tint ?? Color.White).ToVector3();

        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.Default;
        foreach (var part in model.Parts)
        {
            _effect.Texture = part.Texture ?? _white;
            _effect.DiffuseColor = part.Colour * shade;
            DrawPart(part);
        }
    }

    // a dark copy flattened onto the floor, under the light, fading as they go up
    public void DrawShadow(Fighter fighter, StageDefinition stage, ArenaDefinition? arena, float cameraX, float cameraY, long tick)
    {
        if (!Pose(fighter, tick, out var model, out var state))
            return;
        Begin(stage, arena, cameraX, cameraY, tick);
        float height = Math.Max(0f, -fighter.Y.ToFloat());
        var flatten = Matrix.CreateShadow(new Vector3(0.3f, -1f, -0.45f), new Plane(Vector3.Up, 0f));
        _effect.World = WorldOf(fighter, stage, state, 1f, tick) * flatten * Matrix.CreateTranslation(0f, 0.15f, 0f);
        _effect.SetBoneTransforms(state.Skin);
        Unlit(Vector3.Zero);
        _effect.Alpha = 0.5f * Math.Clamp(1f - height / 120f, 0f, 1f);

        _device.BlendState = BlendState.AlphaBlend;
        _device.DepthStencilState = ShadowState;
        foreach (var part in model.Parts)
        {
            _effect.Texture = _white;
            _effect.DiffuseColor = Vector3.Zero;
            DrawPart(part);
        }
    }

    // the fighter's shape glowing in one colour, added on top (buffs, super pauses, ki charging)
    public void DrawGlow(Fighter fighter, StageDefinition stage, ArenaDefinition? arena, float cameraX, float cameraY, long tick, Color colour)
    {
        if (!Pose(fighter, tick, out var model, out var state))
            return;
        Begin(stage, arena, cameraX, cameraY, tick);
        _effect.World = WorldOf(fighter, stage, state, 1f, tick);
        _effect.SetBoneTransforms(state.Skin);
        Unlit(colour.ToVector3() * (colour.A / 255f));
        _effect.Alpha = 1f;

        _device.BlendState = BlendState.Additive;
        _device.DepthStencilState = DepthStencilState.DepthRead;
        foreach (var part in model.Parts)
        {
            _effect.Texture = _white;
            _effect.DiffuseColor = Vector3.Zero;
            DrawPart(part);
        }
    }

    // ---- posing --------------------------------------------------------------------------------------

    // works out the fighter's pose for this tick (once, however many times they're drawn)
    private bool Pose(Fighter fighter, long tick, out FighterModel model, out State state)
    {
        state = _states.GetOrCreateValue(fighter);
        var found = ModelFor(fighter);
        if (found == null)
        {
            model = null!;
            return false;
        }
        model = found;
        if (state.Positions.Length != model.BoneCount)
            Prepare(fighter, model, state);
        if (state.LastTick == tick)
            return true;
        int elapsed = state.LastTick < 0 || tick < state.LastTick ? 0 : (int)(tick - state.LastTick);
        state.LastTick = tick;

        // How many ticks the fighter really lived through: the fight counts StateTime up once a tick, except
        // in hit stop and super freezes, and starts it again at 0 in a new state.
        bool reentered = fighter.State != state.FightState || fighter.StateTime < state.StateTime;
        int advanced = reentered ? Math.Min(elapsed, fighter.StateTime + 1) : Math.Min(elapsed, fighter.StateTime - state.StateTime);
        state.FightState = fighter.State;
        state.StateTime = fighter.StateTime;
        float x = fighter.X.ToFloat();
        float moved = MathF.Abs(x - state.LastX);
        state.LastX = x;

        // turning round swings through facing the camera rather than flipping
        float wanted = fighter.Facing > 0 ? 0f : -MathF.PI;
        if (!state.Turned)
        {
            // the first time they're drawn they're already facing the right way
            state.Yaw = wanted;
            state.Turned = true;
        }
        float step = MathF.PI / TurnTicks * advanced;
        state.Yaw = MathF.Abs(wanted - state.Yaw) <= step ? wanted : state.Yaw + MathF.Sign(wanted - state.Yaw) * step;

        // which animation, and how far into it the fight is
        var name = fighter.Animation?.Name is { Length: > 0 } n ? n : "stand";
        var (ticks, length, strike, activeEnd) = FightClock(fighter);
        var timing = TimingOf(name, strike);
        // the same move or hit again from the start (a fall carries on through a juggle instead)
        bool restarted = name == state.Name && reentered
                         && timing is Timing.Strike or Timing.Reaction or Timing.Lead or Timing.Land;
        if (name != state.Name || restarted)
            Start(model, state, name, timing, strike, length, tick);

        state.AnimClock += advanced;
        if (fighter.CurrentFrame is { Time: < 0 })
            state.HoldTicks += advanced;
        Fly(fighter, state, advanced, reentered);

        var clip = state.Clip;
        if (clip != null)
        {
            float seconds;
            if (timing == Timing.Loop && clip.Travel > 0.01f && state.Scale > 0)
            {
                // a walk: one stride of the clip for every stride's worth of ground actually covered - but a
                // 2D fighter walks faster than anyone really does, so between half and twice the clip's own pace
                float pace = advanced > 0 ? moved / (clip.Travel * state.Scale) / (advanced / 60f) : 0f;
                state.Stride += Math.Clamp(pace, Slowest, Fastest) * advanced / 60f;
                seconds = state.Stride;
            }
            else
                seconds = ClipTime(fighter, state, clip, ticks + state.HoldTicks, length, strike, activeEnd);
            model.Sample(clip, seconds, timing is Timing.Loop or Timing.Guard, state.Target, state.TargetRotations);
        }
        else
        {
            // nothing at all to show: hold whatever pose they're in
            Array.Copy(state.Positions, state.Target, model.BoneCount);
            Array.Copy(state.Rotations, state.TargetRotations, model.BoneCount);
        }

        // eased blend from the old pose into the new (on screen ticks, so a hit's pose shows through hit stop)
        float t = state.Blend <= 0 ? 1f : Math.Clamp((tick - state.BlendStart) / (float)state.Blend, 0f, 1f);
        t = t * t * (3f - 2f * t);
        for (int i = 0; i < model.BoneCount; i++)
        {
            state.Positions[i] = Vector3.Lerp(state.FromPositions[i], state.Target[i], t);
            state.Rotations[i] = Quaternion.Slerp(state.FromRotations[i], state.TargetRotations[i], t);
        }
        model.Skin(state.Positions, state.Rotations, state.Worlds, state.Skin);
        return true;
    }

    private static Timing TimingOf(string name, int strike) => name switch
    {
        "stand" or "crouch" or "walk-forward" or "walk-back" or "run" or "dazed" or "charge" or "win"
            or "turn" or "crouch-turn" => Timing.Loop,
        "guard-stand" or "guard-crouch" or "guard-air" => Timing.Guard,
        "jump-up" or "jump-forward" or "jump-back" or "hop-back" => Timing.Air,
        "fall" => Timing.Fall,
        "bounce" => Timing.Bounce,
        "lie-down" => Timing.Lie,
        "jump-start" or "stand-to-crouch" or "crouch-to-stand" or "get-up" => Timing.Lead,
        "land" => Timing.Land,
        _ => strike >= 0 ? Timing.Strike : Timing.Reaction
    };

    // a new animation: pick its clip and ease into it
    private static void Start(FighterModel model, State state, string name, Timing timing, int strike, int length, long tick)
    {
        // springing up uses the jump's own crouch, so it flows straight into the jump
        var clip = name == "jump-start" ? Find(model, "jump-up") : Find(model, name);

        // landing carries on the jump (or flying kick) they were in, from the moment its feet met the floor
        float landFrom = 0f;
        if (timing == Timing.Land)
        {
            if (state.Clip is { } previous && state.Timing is Timing.Air or Timing.Strike && previous.Marker("touchdown") > 0f)
            {
                clip = previous;
                landFrom = previous.Marker("touchdown");
            }
            else if (clip != null)
                landFrom = Math.Max(0f, clip.Marker("touchdown") > 0f ? clip.Marker("touchdown") : clip.Marker("in"));
        }

        // a stance going on in the same clip (stand, turn, stand) just keeps going
        bool carryOn = clip == state.Clip && timing is Timing.Loop or Timing.Guard && state.Timing is Timing.Loop or Timing.Guard;
        if (!carryOn)
        {
            Array.Copy(state.Positions, state.FromPositions, model.BoneCount);
            Array.Copy(state.Rotations, state.FromRotations, model.BoneCount);
            state.BlendStart = tick;
            state.Blend = name.StartsWith("hit-") || name.StartsWith("guard-hit") ? HitBlendTicks : BlendTicks;
            // a quick attack has to be fully in its own pose by the tick it lands, or the punch shows up late;
            // a quick step (crouching, landing) has to be in it by the time it's over
            if (strike >= 0)
                state.Blend = Math.Min(state.Blend, strike);
            if (timing is Timing.Lead or Timing.Land && length > 0)
                state.Blend = Math.Min(state.Blend, length);
            state.AnimClock = 0;
        }
        if (timing is Timing.Air or Timing.Fall)
        {
            state.Flight = 0;
            state.FlightProgress = 0f;
        }
        state.HoldTicks = 0;
        state.Name = name;
        state.Timing = timing;
        state.Clip = clip;
        state.LandFrom = landFrom;
    }

    // How far through their time in the air they are, from where they are and how fast they're going: the
    // ticks flown so far against the ticks it'll take to come down. Gravity is read off the fight itself
    // (how much the fall speed grows each tick) - the smallest growth seen, as a hit can shove them down
    // harder for a tick. It never goes backwards, so a juggle doesn't stand them up.
    private static void Fly(Fighter fighter, State state, int advanced, bool reentered)
    {
        float velY = fighter.VelY.ToFloat();
        bool airborne = fighter.IsAirborne;
        float pull = velY - state.VelY;
        if (advanced == 1 && !reentered && state.WasAirborne && airborne && pull > 1e-4f)
            state.Gravity = state.Gravity > 0f ? Math.Min(state.Gravity, pull) : pull;
        state.VelY = velY;
        state.WasAirborne = airborne;

        if (state.Timing is not (Timing.Air or Timing.Fall))
            return;
        state.Flight += advanced;
        float progress;
        if (!airborne)
            progress = 1f;
        else if (state.Gravity <= 0f)
            progress = state.FlightProgress; // the first tick of the first jump: no idea of the pull yet
        else
        {
            // y is down in the fight, so height and speed upwards are both the other way round
            float height = Math.Max(0f, -fighter.Y.ToFloat());
            float rising = -velY;
            float left = (rising + MathF.Sqrt(Math.Max(0f, rising * rising + 2f * state.Gravity * height))) / state.Gravity;
            progress = state.Flight / Math.Max(state.Flight + left, 1e-3f);
        }
        state.FlightProgress = Math.Clamp(Math.Max(state.FlightProgress, progress), 0f, 1f);
    }

    private static void Prepare(Fighter fighter, FighterModel model, State state)
    {
        int n = model.BoneCount;
        state.Positions = new Vector3[n];
        state.Rotations = new Quaternion[n];
        state.FromPositions = new Vector3[n];
        state.FromRotations = new Quaternion[n];
        state.Target = new Vector3[n];
        state.TargetRotations = new Quaternion[n];
        state.Worlds = new Matrix[n];
        state.Skin = new Matrix[n];
        state.LastX = fighter.X.ToFloat();

        // start in the stance, not crumpled at the origin
        var stand = Find(model, "stand");
        if (stand != null)
        {
            model.Sample(stand, 0f, true, state.Positions, state.Rotations);
            Array.Copy(state.Positions, state.FromPositions, n);
            Array.Copy(state.Rotations, state.FromRotations, n);
        }
        else
        {
            for (int i = 0; i < n; i++)
                state.Rotations[i] = state.FromRotations[i] = Quaternion.Identity;
        }

        // as tall as the fighter's sprite: the top of their standing hurtbox, in stage units
        float spriteHeight = 0f;
        foreach (var frame in fighter.Character.FindAnimation(0)?.Frames ?? Array.Empty<Core.Air.AirFrame>())
            foreach (var box in frame.HurtBoxes)
                spriteHeight = Math.Max(spriteHeight, -box.Top);
        float stageHeight = spriteHeight > 0 ? spriteHeight * fighter.Scale.ToFloat() : 90f;
        state.Scale = model.Height > 0 ? stageHeight / model.Height : 50f;
    }

    private static FighterModel.Clip? Find(FighterModel model, string name)
    {
        var wanted = name;
        for (int step = 0; step < 8 && wanted.Length > 0; step++)
        {
            if (model.Clips.TryGetValue(wanted, out var clip))
                return clip;
            wanted = Nearest.TryGetValue(wanted, out var instead) ? instead : "";
        }
        // a special or anything else unknown: a punch is better than standing still
        if (name.Contains("kick") && model.Clips.TryGetValue("front-kick", out var kick))
            return kick;
        if (model.Clips.TryGetValue("straight", out var punch) && !name.StartsWith("hit"))
            return punch;
        return model.Clips.TryGetValue("stand", out var stand) ? stand : null;
    }

    // Ticks since the fight's animation started, its length (-1 if it holds forever), the tick the blow lands
    // (-1 for none) and the tick it stops hitting. The blow is the first frame with a hitbox, or the frame a
    // projectile is fired on (a ki blast has no hitbox of its own). A beam keeps the pose until it's done.
    private static (int Ticks, int Length, int Strike, int ActiveEnd) FightClock(Fighter fighter)
    {
        var animation = fighter.Animation;
        if (animation == null)
            return (0, 0, -1, -1);
        var shot = fighter.State == FighterState.Attack ? fighter.ActiveState?.Projectile : null;
        int shotFrame = shot != null ? shot.Frame - 1 : -1; // the fight counts frames from 1
        int ticks = 0, length = 0, strike = -1, activeEnd = -1;
        bool forever = false, hitting = false;
        for (int i = 0; i < animation.Frames.Count; i++)
        {
            var frame = animation.Frames[i];
            bool boxes = frame.AttackBoxes.Count > 0;
            if (strike < 0 && (boxes || i == shotFrame))
            {
                strike = length;
                hitting = boxes;
            }
            else if (hitting && !boxes)
            {
                activeEnd = length;
                hitting = false;
            }
            if (i < fighter.FrameIndex)
                ticks += Math.Max(frame.Time, 0);
            else if (i == fighter.FrameIndex && frame.Time > 0)
                ticks += (int)(fighter.FrameProgress * frame.Time);
            forever |= frame.Time < 0;
            length += Math.Max(frame.Time, 0);
        }
        if (hitting)
            activeEnd = length;
        if (strike >= 0 && activeEnd < 0)
            activeEnd = strike;
        if (shot is { Hits: > 1 } && strike >= 0)
        {
            int recovery = Math.Max(animation.Frames[animation.Frames.Count - 1].Time, 0);
            int lastAim = forever ? strike + shot.Life : Math.Min(strike + shot.Life, length - recovery);
            activeEnd = Math.Max(activeEnd, lastAim);
        }
        return (ticks, forever ? -1 : length, strike, activeEnd);
    }

    // where in the clip to be, by the animation's Timing (ticks here count the frames that hold forever too)
    private static float ClipTime(Fighter fighter, State state, FighterModel.Clip clip, int ticks, int length, int strike, int activeEnd)
    {
        float takeoff = clip.Marker("takeoff"), touchdown = clip.Marker("touchdown");
        float fall = clip.Marker("fall"), down = clip.Marker("down");
        switch (state.Timing)
        {
            case Timing.Loop:
                return state.AnimClock / 60f;

            case Timing.Guard:
                return state.AnimClock / 60f * GuardPace;

            case Timing.Air when takeoff >= 0f && touchdown > takeoff:
                return takeoff + (touchdown - takeoff) * state.FlightProgress;

            case Timing.Fall when fall >= 0f && down > fall:
                return fall + (down - fall) * state.FlightProgress;

            case Timing.Bounce when down >= 0f:
                return Math.Min(down + state.AnimClock / 60f, clip.Length);

            case Timing.Lie when down >= 0f:
                return clip.Length;

            case Timing.Lead:
            {
                // ends exactly where the next thing starts: the jump's takeoff, or where the clip stops moving
                float end = state.Name == "jump-start" && takeoff > 0f ? takeoff : End(clip);
                float start = Math.Min(end, Math.Max(Math.Max(0f, clip.Marker("in")), end - LeadFastest * Math.Max(length, 1) / 60f));
                return start + (end - start) * Progress(ticks, length);
            }

            case Timing.Land:
            {
                float from = state.LandFrom;
                float to = Math.Max(from, Math.Min(End(clip), from + LandFastest * Math.Max(length, 1) / 60f));
                return from + (to - from) * Progress(ticks, length);
            }

            case Timing.Strike when clip.Contact > 0f && clip.Contact < clip.Length:
            {
                float contact = clip.Contact;
                // the wind-up over the fight's start-up, cut into rather than rushed past twice its speed
                float begin = Math.Min(contact, Math.Max(Math.Max(0f, clip.Marker("in")), contact - Fastest * strike / 60f));
                if (ticks <= strike)
                    return strike > 0 ? begin + (contact - begin) * ticks / strike : contact;

                // held out while it's hitting, then the recovery over what's left (at its own pace if the
                // fight just holds the last frame, like an air attack until they land)
                float t = contact + (Math.Min(ticks, activeEnd) - strike) / 60f * ActiveDrift;
                if (ticks > activeEnd)
                {
                    float rate = length > activeEnd
                        ? Math.Clamp((End(clip) - t) / ((length - activeEnd) / 60f), Slowest, Fastest)
                        : 1f;
                    t += (ticks - activeEnd) / 60f * rate;
                }
                t = Math.Min(t, clip.Length);
                // still in the air: never past the clip's own landing
                if (fighter.IsAirborne && touchdown > contact)
                    t = Math.Min(t, touchdown - 1f / clip.Fps);
                return t;
            }

            default:
            {
                // from where the clip gets going, at its own pace - or squeezed or stretched (within limits)
                // into the fight's animation if it has an end
                float from = Math.Max(0f, clip.Marker("in"));
                float span = Math.Max(End(clip) - from, 0f);
                int clock = state.Timing == Timing.Strike ? ticks : state.AnimClock;
                float rate = length > 0 ? Math.Clamp(span / (length / 60f), Slowest, Fastest) : 1f;
                return Math.Min(from + clock / 60f * rate, clip.Length);
            }
        }
    }

    // where the clip stops really moving (or its last frame)
    private static float End(FighterModel.Clip clip)
    {
        float end = clip.Marker("out");
        return end > 0f ? end : clip.Length;
    }

    private static float Progress(int ticks, int length) => length > 0 ? Math.Clamp(ticks / (float)length, 0f, 1f) : 1f;

    // ---- drawing -------------------------------------------------------------------------------------

    private Matrix WorldOf(Fighter fighter, StageDefinition stage, State state, float squash, long tick)
    {
        // the fight's x is measured across the stage's own width; the scene's from the middle of the screen
        float x = fighter.X.ToFloat() + stage.LocalWidth / 2f - ArenaDefinition.ScreenWidth / 2f;
        if (fighter.IsShaking)
            x += (tick & 2) == 0 ? 1 : -1;
        float y = -fighter.Y.ToFloat();
        return Matrix.CreateScale(state.Scale, state.Scale * squash, state.Scale)
               * Matrix.CreateRotationY(state.Yaw)
               * Matrix.CreateTranslation(x, y, 0f);
    }

    private void Begin(StageDefinition stage, ArenaDefinition? arena, float cameraX, float cameraY, long tick)
    {
        var (view, projection) = SceneRenderer.CameraFor(stage, arena, cameraX, cameraY);
        _effect.View = view;
        _effect.Projection = projection;
        if (arena != null)
            SceneRenderer.ApplyLights(_effect, arena, tick);
        else
            _effect.EnableDefaultLighting();
        // the fighters stand out a touch more than the room: a little extra fill
        _effect.AmbientLightColor += new Vector3(0.12f);
        var scene = arena?.Scene;
        _effect.FogEnabled = scene != null && scene.FogEnd > scene.FogStart;
        if (scene != null && _effect.FogEnabled)
        {
            _effect.FogColor = new Vector3(scene.FogColour.R, scene.FogColour.G, scene.FogColour.B) / 255f;
            _effect.FogStart = scene.FogStart;
            _effect.FogEnd = scene.FogEnd;
        }
        _device.RasterizerState = RasterizerState.CullNone;
        _device.SamplerStates[0] = SamplerState.LinearClamp;
    }

    // no lights at all - just a flat colour (shadows, glows)
    private void Unlit(Vector3 emissive)
    {
        _effect.AmbientLightColor = Vector3.Zero;
        _effect.DirectionalLight0.Enabled = false;
        _effect.DirectionalLight1.Enabled = false;
        _effect.DirectionalLight2.Enabled = false;
        _effect.SpecularColor = Vector3.Zero;
        _effect.EmissiveColor = emissive;
        _effect.FogEnabled = false;
    }

    private void DrawPart(FighterModel.Part part)
    {
        _device.SetVertexBuffer(part.Vertices);
        _device.Indices = part.Indices;
        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, part.Indices.IndexCount / 3);
        }
    }

    public void Dispose()
    {
        foreach (var model in _models.Values)
            model?.Dispose();
        _effect.Dispose();
        _white.Dispose();
    }
}
