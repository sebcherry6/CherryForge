namespace CherryForge.Core.Characters;

// Every key used in fighter.json, in one place, so the loader and the MUGEN importer always agree.
public static class FighterJson
{
    public const string FormatName = "cherryforge-fighter";
    public const int CurrentVersion = 1;

    // top level
    public const string Format = "format";
    public const string Version = "version";
    public const string Name = "name";
    public const string DisplayName = "displayName";
    public const string Author = "author";
    public const string LocalSize = "localSize";
    public const string Stats = "stats";
    public const string Sprites = "sprites";
    public const string Animations = "animations";
    public const string Moves = "moves";
    public const string Specials = "specials";
    public const string Combos = "combos";
    public const string Enhanced = "enhanced";
    public const string Note = "note";
    public const string Profile = "profile";

    // stats
    public const string Life = "life";
    public const string Power = "power";
    public const string Attack = "attack";
    public const string Defence = "defence";
    public const string GroundBack = "groundBack";
    public const string GroundFront = "groundFront";
    public const string Height = "height";
    public const string WalkForward = "walkForward";
    public const string WalkBack = "walkBack";
    public const string RunForward = "runForward";
    public const string RunBack = "runBack";
    public const string JumpUp = "jumpUp";
    public const string JumpForward = "jumpForward";
    public const string JumpBack = "jumpBack";
    public const string Gravity = "gravity";
    public const string StandFriction = "standFriction";
    public const string CrouchFriction = "crouchFriction";

    // sprites
    public const string File = "file";
    public const string Axis = "axis";

    // animations
    public const string LoopStart = "loopStart";
    public const string Frames = "frames";
    public const string Sprite = "sprite";
    public const string Clean = "clean";
    public const string Ticks = "ticks";
    public const string Offset = "offset";
    public const string Flip = "flip";
    public const string Hurt = "hurt";
    public const string Hit = "hit";

    // moves
    public const string Animation = "animation";
    public const string Stance = "stance";
    public const string Physics = "physics";
    public const string Velocity = "velocity";
    public const string Hits = "hits";
    public const string SuperPause = "superPause";
    public const string Buff = "buff";
    public const string Speed = "speed";
    public const string Counter = "counter";
    public const string Finish = "finish";
    public const string Effect = "effect";
    public const string Grab = "grab";
    public const string Escape = "escape";
    public const string Armour = "armour";
    public const string Projectile = "projectile";
    public const string Behind = "behind";
    public const string Range = "range";
    public const string Meltdown = "meltdown";
    public const string Steps = "steps";
    public const string Frame = "frame";
    public const string Move = "move";
    public const string Ki = "ki";
    public const string Energy = "energy";
    public const string Colour = "colour";
    public const string Size = "size";
    public const string Kind = "kind";
    public const string Gather = "gather";
    public const string Box = "box";
    public const string Every = "every";
    public const string Cinematic = "cinematic";
    public const string Beats = "beats";
    public const string Launch = "launch";
    public const string Attacker = "attacker";
    public const string Victim = "victim";
    public const string Gap = "gap";
    public const string Lift = "lift";
    public const string AttackerLift = "attackerLift";
    public const string Glide = "glide";
    public const string Fx = "fx";
    public const string Zoom = "zoom";

    // hits
    public const string Damage = "damage";
    public const string Chip = "chip";
    public const string Guard = "guard";
    public const string CanHit = "canHit";
    public const string Pause = "pause";
    public const string Strength = "strength";
    public const string HitTime = "hitTime";
    public const string SlideTime = "slideTime";
    public const string GroundVelocity = "groundVelocity";
    public const string AirVelocity = "airVelocity";
    public const string Knockdown = "knockdown";
    public const string WallBounce = "wallBounce";

    // specials
    public const string Inputs = "inputs";
    public const string Command = "command";
    public const string Time = "time";
    public const string Air = "air";

    // stance and physics are written as words in the file, letters inside the engine (MUGEN's S/C/A/L/N)
    public static string StanceWord(char letter) => letter switch
    {
        'S' => "stand",
        'C' => "crouch",
        'A' => "air",
        'L' => "lying",
        _ => "none"
    };

    public static char StanceLetter(string word) => word.Trim().ToLowerInvariant() switch
    {
        "stand" => 'S',
        "crouch" => 'C',
        "air" => 'A',
        "lying" => 'L',
        _ => 'N'
    };
}
