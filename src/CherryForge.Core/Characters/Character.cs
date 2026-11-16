using CherryForge.Core.Air;
using CherryForge.Core.Cmd;
using CherryForge.Core.Cns;
using CherryForge.Core.Sff;
using CherryForge.Core.Text;

namespace CherryForge.Core.Characters;

// Everything loaded for one character: sprites, animations, constants, states and special moves.
// Loaded once and shared - two players using the same character share one Character.
public sealed class Character
{
    private readonly int _sharedPaletteIndex;

    public CharacterDefinition Definition { get; }
    public SffFile Sprites { get; }
    public AirFile Animations { get; }
    public CharacterConstants Constants { get; }
    public IReadOnlyDictionary<int, StateDefinition> States { get; }
    public IReadOnlyList<SpecialMove> SpecialMoves { get; }

    public string DisplayName => Definition.DisplayName;

    private Character(
        CharacterDefinition definition,
        SffFile sprites,
        AirFile animations,
        CharacterConstants constants,
        IReadOnlyDictionary<int, StateDefinition> states,
        IReadOnlyList<SpecialMove> specialMoves)
    {
        Definition = definition;
        Sprites = sprites;
        Animations = animations;
        Constants = constants;
        States = states;
        SpecialMoves = specialMoves;
        _sharedPaletteIndex = sprites.PaletteIndexOf(1, 1);
    }

    public static Character Load(string defPath)
    {
        var definition = CharacterDefinition.Load(defPath);
        var states = new Dictionary<int, StateDefinition>();
        CharacterConstants? constants = null;

        foreach (var stateFile in definition.StateFiles.Where(File.Exists))
        {
            var ini = IniFile.Load(stateFile);
            constants ??= ini.Find("Data") != null ? CharacterConstants.FromCns(ini) : null;
            StateReader.ReadInto(ini, states);
        }

        var moves = definition.CommandFile != null && File.Exists(definition.CommandFile)
            ? MoveListReader.Read(IniFile.Load(definition.CommandFile))
            : Array.Empty<SpecialMove>();

        return new Character(
            definition,
            SffFile.Load(definition.SpriteFile),
            AirFile.Load(definition.AnimationFile),
            constants ?? new CharacterConstants(),
            states,
            moves);
    }

    // Character sprites are drawn with the palette the player picked (1,1 / 1,2 ...), so P2 can be
    // a different colour. Sprites with their own palette (portraits etc) keep theirs.
    public SffPalette GetPalette(SffSprite sprite, int paletteNumber)
    {
        if (sprite.PaletteIndex == _sharedPaletteIndex && Sprites.FindPalette(1, paletteNumber) is SffPalette chosen)
            return chosen;
        return Sprites.GetPalette(sprite);
    }
}
