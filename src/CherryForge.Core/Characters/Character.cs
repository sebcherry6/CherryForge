using CherryForge.Core.Air;
using CherryForge.Core.Cmd;
using CherryForge.Core.Cns;

namespace CherryForge.Core.Characters;

// Everything loaded for one fighter from its fighter.json: animations, stats, moves, special moves,
// sprites and the combos its move list suggests. Loaded once and shared between both players.
public sealed class Character
{
    public required string Name { get; init; }
    public required string DisplayName { get; init; }
    public string Author { get; init; } = "";

    // the folder (or .def) name - what roster.json uses to find this fighter
    public string Id { get; init; } = "";

    private FighterProfile? _profile;
    public FighterProfile Profile
    {
        get => _profile ?? FighterProfile.From(DisplayName);
        init => _profile = value;
    }

    // the coordinate space the character was drawn for (320x240 for classic MUGEN content)
    public int LocalWidth { get; init; } = 320;
    public int LocalHeight { get; init; } = 240;

    public required CharacterConstants Constants { get; init; }
    public required IReadOnlyDictionary<int, AirAction> Animations { get; init; }
    public required IReadOnlyDictionary<int, StateDefinition> States { get; init; }
    public required IReadOnlyList<SpecialMove> SpecialMoves { get; init; }
    public required ICharacterSprites Sprites { get; init; }

    // combos to try, shown in the move list (fighter.json "combos")
    public IReadOnlyList<ComboDefinition> Combos { get; init; } = Array.Empty<ComboDefinition>();

    public AirAction? FindAnimation(int number) => Animations.TryGetValue(number, out var action) ? action : null;

    // a fighter.json - CherryForge's own format, the only one there is
    public static Character Load(string path) =>
        Path.GetFileName(path).Equals(NativeCharacterLoader.FileName, StringComparison.OrdinalIgnoreCase)
            ? NativeCharacterLoader.Load(path)
            : throw new InvalidDataException($"{path} isn't a fighter.json");
}
