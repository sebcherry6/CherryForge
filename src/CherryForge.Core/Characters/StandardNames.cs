namespace CherryForge.Core.Characters;

// The names fighter.json uses for the animations and moves the engine looks for.
// Inside the engine they're still MUGEN's standard numbers (stand = 0, light punch = 200...),
// so both formats run through exactly the same fight code.
//
// Anything not on these lists is fine too: "anim-1000" / "move-1000" keeps a specific number,
// and any other name gets a free number when the fighter loads.
public static class StandardNames
{
    public static readonly IReadOnlyDictionary<string, int> Animations = new Dictionary<string, int>
    {
        ["stand"] = 0,
        ["turn"] = 5,
        ["crouch-turn"] = 6,
        ["stand-to-crouch"] = 10,
        ["crouch"] = 11,
        ["crouch-to-stand"] = 12,
        ["walk-forward"] = 20,
        ["walk-back"] = 21,
        ["jump-start"] = 40,
        ["jump-up"] = 41,
        ["jump-forward"] = 42,
        ["jump-back"] = 43,
        ["land"] = 47,
        ["run"] = 100,
        ["hop-back"] = 105,
        ["guard-stand"] = 130,
        ["guard-crouch"] = 131,
        ["guard-air"] = 132,
        ["guard-hit-stand"] = 150,
        ["guard-hit-crouch"] = 151,
        ["guard-hit-air"] = 152,
        ["lose-time-over"] = 170,
        ["win"] = 181,
        ["intro"] = 190,
        ["taunt"] = 195,
        ["charge"] = 197,   // powering up: holding Forge + down
        ["hit-high-light"] = 5000,
        ["hit-high-medium"] = 5001,
        ["hit-high-hard"] = 5002,
        ["hit-low-light"] = 5010,
        ["hit-low-medium"] = 5011,
        ["hit-low-hard"] = 5012,
        ["hit-crouch-light"] = 5020,
        ["hit-crouch-medium"] = 5021,
        ["hit-crouch-hard"] = 5022,
        ["fall"] = 5050,
        ["bounce"] = 5101,
        ["lie-down"] = 5110,
        ["get-up"] = 5120,
        ["dazed"] = 5300,
        ["thrown"] = 5320   // held by someone throwing them, waiting to be thrown
    };

    // normals use MUGEN's numbering: x = +0, y = +10, z = +20, a = +30, b = +40, c = +50
    public static readonly IReadOnlyDictionary<string, int> Moves = new Dictionary<string, int>
    {
        ["taunt"] = 195,
        // light punch + light kick together, close up. Holding back picks the back throw.
        ["throw"] = 800,
        ["throw-back"] = 810,
        ["stand-x"] = 200,
        ["stand-y"] = 210,
        ["stand-z"] = 220,
        ["stand-a"] = 230,
        ["stand-b"] = 240,
        ["stand-c"] = 250,
        ["crouch-x"] = 400,
        ["crouch-y"] = 410,
        ["crouch-z"] = 420,
        ["crouch-a"] = 430,
        ["crouch-b"] = 440,
        ["crouch-c"] = 450,
        ["air-x"] = 600,
        ["air-y"] = 610,
        ["air-z"] = 620,
        ["air-a"] = 630,
        ["air-b"] = 640,
        ["air-c"] = 650
    };

    // custom names with no number get one from here up
    public const int FirstFreeAnimation = 20000;
    public const int FirstFreeMove = 20000;

    public static string AnimationName(int number) => NameFor(Animations, number, "anim");

    public static string MoveName(int number) => NameFor(Moves, number, "move");

    // "anim-1000" -> 1000
    public static int? NumberIn(string name, string prefix) =>
        name.StartsWith(prefix + "-", StringComparison.Ordinal) && int.TryParse(name[(prefix.Length + 1)..], out int number)
            ? number
            : null;

    private static string NameFor(IReadOnlyDictionary<string, int> names, int number, string prefix)
    {
        foreach (var (name, value) in names)
        {
            if (value == number)
                return name;
        }
        return $"{prefix}-{number}";
    }
}
