using CherryForge.Core.Characters;
using CherryForge.Core.Cns;
using CherryForge.Core.Numerics;

namespace CherryForge.Core.Fight;

// One player's fighter during a match.
// The class is split over a few files:
//   Fighter.cs            position, physics and the per-tick update
//   Fighter.Animation.cs  AIR playback
//   Fighter.Control.cs    turning input into walking, jumping, guarding and attacks
//   Fighter.Combat.cs     hit boxes, taking hits, knockdowns
//
// Positions are in stage coordinates: x = 0 is the middle of the stage, y = 0 is the ground, up is negative.
public sealed partial class Fighter
{
    public Character Character { get; }
    public int PlayerNumber { get; }
    public int PaletteNumber { get; }
    private CharacterConstants Constants => Character.Constants;
    private readonly FighterTuning _tuning;

    // all gameplay numbers are fixed-point so every machine computes exactly the same fight
    public Fix X { get; private set; }
    public Fix Y { get; private set; }

    // VelX is relative to facing (positive = forward), like MUGEN
    public Fix VelX { get; private set; }
    public Fix VelY { get; private set; }
    public int Facing { get; private set; } = 1;

    public int Life { get; private set; }
    public int MaxLife => Constants.Life;
    public int Power { get; private set; }
    // one meter for everyone: four bars of ki (Fighter.Ki.cs)
    public int MaxPower => MaxKi;

    public FighterState State { get; private set; }
    public int StateTime { get; private set; }

    // the match turns this off during intros, round calls and after a KO
    public bool ControlEnabled { get; set; }

    // while above 0 the fighter is frozen (the little stop when a hit lands)
    public int HitPause { get; internal set; }

    public bool IsKnockedOut { get; private set; }
    public bool StartedMoveThisTick { get; private set; }

    // how many moves they've started this round - tells one move's hits apart from the next one's
    public int MoveCount { get; private set; }

    // The fight runs in classic 320-wide stage units. A fighter drawn at a bigger size (an HD fighter
    // with "localSize": [1280, 960]) has every distance, speed and box scaled down to fit:
    // Scale = 320 / its width, so 0.25 for 1280. Classic 320 fighters get exactly 1.
    public const int WorldWidth = 320;
    public Fix Scale { get; }

    public CommandRecognizer Commands { get; } = new();
    private FighterInput _input;

    public bool IsAirborne => Y < Fix.Zero || VelY < Fix.Zero;

    public Fighter(Character character, int playerNumber, int paletteNumber)
    {
        Character = character;
        PlayerNumber = playerNumber;
        PaletteNumber = paletteNumber;
        Scale = character.LocalWidth > 0 && character.LocalWidth != WorldWidth
            ? (Fix)WorldWidth / character.LocalWidth
            : Fix.One;
        _tuning = FighterTuning.From(character.Constants, Scale);
        Life = MaxLife;
    }

    public void ResetForRound(Fix x, int facing, bool playIntro)
    {
        X = x;
        Y = Fix.Zero;
        VelX = Fix.Zero;
        VelY = Fix.Zero;
        Facing = facing;
        Life = MaxLife;
        IsKnockedOut = false;
        HitPause = 0;
        JuggleCount = 0;
        Overheated = false;
        SetPower(Math.Max(Power, StartingKi));
        ComboHits = 0;
        _comboMoves = 0;
        _comboSource = 0;
        MoveCount = 0;
        _wallBounce = false;
        Commands.Clear();
        ClearAbilities();

        if (playIntro && HasAnim(190))
            SetState(FighterState.Intro, 190, loop: false);
        else
            SetState(FighterState.Stand, 0);
    }

    // one tick (1/60 s). Hit pause, collisions, pushing and the camera are the Match's job.
    public void Update(FighterInput input, Fighter opponent)
    {
        StartedMoveThisTick = false;
        Landed = false;
        TickBuff();
        _input = ControlEnabled ? input : FighterInput.None;
        Commands.Record(_input, Facing);

        StateTime++;
        RunState(opponent);
        ApplyPhysics();
        AdvanceAnimation();
    }

    // during hit pause the fighter is frozen, but inputs still go into the command buffer
    // so a special can be lined up while the hit lands
    internal void BufferInput(FighterInput input) =>
        Commands.Record(ControlEnabled ? input : FighterInput.None, Facing, frozen: true);

    // the Match calls this when the opponent has moved to the other side
    internal bool CanTurn =>
        !IsAirborne && HitPause == 0
        && State is FighterState.Stand or FighterState.Walk or FighterState.Crouch or FighterState.Land or FighterState.Guard;

    internal void TurnAround()
    {
        Facing = -Facing;
        VelX = Fix.Zero;

        if (State == FighterState.Crouch || (State == FighterState.Guard && AnimNumber == 131))
            SetState(FighterState.Crouch, HasAnim(6) ? 6 : 11, loop: false);
        else
            SetState(FighterState.Stand, HasAnim(5) ? 5 : 0, loop: false);
    }

    private void RunState(Fighter opponent)
    {
        switch (State)
        {
            case FighterState.Intro:
                if (AnimFinished)
                    SetState(FighterState.Stand, 0);
                break;

            case FighterState.Stand:
            case FighterState.Walk:
            case FighterState.Crouch:
            case FighterState.Guard:
                HandleGroundControl(opponent);
                break;

            case FighterState.JumpStart:
                if (StateTime >= Math.Max(2, Animation?.TotalTime ?? 3))
                    TakeOff();
                break;

            case FighterState.Air:
                HandleAirControl();
                break;

            case FighterState.Land:
                if (AnimFinished || StateTime >= 4)
                    SetState(FighterState.Stand, 0);
                break;

            case FighterState.Run:
                UpdateRun(opponent);
                break;

            case FighterState.Charge:
                UpdateCharge();
                break;

            case FighterState.Cinematic:
                // the Match moves them; nothing to do here
                break;

            case FighterState.Attack:
                UpdateAttack();
                break;

            case FighterState.GuardHit:
            case FighterState.HitStun:
                UpdateStun();
                break;

            case FighterState.Down:
                if (!IsKnockedOut && StateTime >= 50)
                    SetState(FighterState.GetUp, HasAnim(5120) ? 5120 : 0, loop: false);
                break;

            case FighterState.GetUp:
                if (AnimFinished)
                    SetState(FighterState.Stand, 0);
                break;
        }
    }

    private void ApplyPhysics()
    {
        bool wasAirborne = IsAirborne;

        X += VelX * Facing;
        Y += VelY;

        if (wasAirborne)
        {
            VelY += _tuning.Gravity;
            if (Y >= Fix.Zero && VelY > Fix.Zero)
            {
                Y = Fix.Zero;
                OnLanding();
            }
            return;
        }

        ApplyGroundFriction();
    }

    private void ApplyGroundFriction()
    {
        Fix friction = State switch
        {
            FighterState.Stand or FighterState.Land or FighterState.Guard or FighterState.Charge => _tuning.StandFriction,
            FighterState.Crouch => _tuning.CrouchFriction,
            FighterState.Attack => ActiveState?.Physics switch
            {
                'S' => _tuning.StandFriction,
                'C' => _tuning.CrouchFriction,
                _ => Fix.One
            },
            FighterState.Down or FighterState.GetUp => DownFriction,
            FighterState.Intro or FighterState.Win or FighterState.Lose or FighterState.Dazed or FighterState.Cinematic => Fix.Zero,
            _ => Fix.One // walking, running and hit states set their own speed
        };

        VelX *= friction;
        if (Fix.Abs(VelX) < StopSpeed)
            VelX = Fix.Zero;
    }

    private void OnLanding()
    {
        switch (State)
        {
            case FighterState.Fall:
                LandFromFall();
                break;

            case FighterState.Air:
            case FighterState.Attack:
            case FighterState.GuardHit:
            case FighterState.HitStun:
                VelX = Fix.Zero;
                VelY = Fix.Zero;
                SetState(FighterState.Land, HasAnim(47) ? 47 : 0, loop: false);
                break;

            default:
                VelY = Fix.Zero;
                break;
        }
    }

    private void SetState(FighterState state, int anim, bool loop = true)
    {
        State = state;
        StateTime = 0;
        ChangeAnim(anim, loop);

        if (state != FighterState.Attack)
        {
            ActiveState = null;
            ActiveHitDef = null;
        }
    }

    // Match moves fighters apart when they overlap, and keeps them on screen
    internal void Nudge(Fix dx) => X += dx;

    internal void ClampX(Fix min, Fix max) => X = Fix.Clamp(X, min, max);

    internal void AddPower(int amount) => Power = Math.Clamp(Power + amount, 0, MaxPower);

    internal void SetPower(int power) => Power = Math.Clamp(power, 0, MaxPower);

    // starting a gauntlet fight already low counts, so they start it overheated
    internal void SetLife(int life)
    {
        Life = Math.Clamp(life, 1, MaxLife);
        CheckOverheat();
    }

    // the half widths the Match uses to stop fighters walking through each other
    internal (Fix Left, Fix Right) BodySpan() => Facing > 0
        ? (X - _tuning.GroundBack, X + _tuning.GroundFront)
        : (X - _tuning.GroundFront, X + _tuning.GroundBack);

    internal Fix BodyHeight => _tuning.Height;

    // tuning numbers that aren't in the character files
    private static readonly Fix DownFriction = Fix.FromFloat(0.8f);
    private static readonly Fix StopSpeed = Fix.FromFloat(0.05f);
}
