using CherryForge.Core.Air;
using CherryForge.Core.Cmd;
using CherryForge.Core.Cns;
using CherryForge.Core.Sff;
using CherryForge.Core.Text;

namespace CherryForge.Core.Characters;

// Loads a MUGEN character from its .def: SFF sprites, AIR animations, CNS constants and states, CMD specials.
public static class MugenCharacterLoader
{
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

        return new Character
        {
            Name = definition.Name,
            DisplayName = definition.DisplayName,
            Author = definition.Author,
            Id = Path.GetFileNameWithoutExtension(defPath),
            LocalWidth = definition.LocalWidth,
            LocalHeight = definition.LocalHeight,
            Constants = constants ?? new CharacterConstants(),
            Animations = AirFile.Load(definition.AnimationFile).Actions,
            States = states,
            SpecialMoves = moves,
            Sprites = new SffSpriteSet(SffFile.Load(definition.SpriteFile))
        };
    }
}
