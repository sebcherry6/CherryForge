using CherryForge.Core.Characters;
using CherryForge.Core.Import;

// CherryForge command line tools.
//
//   import-mugen <character.def> <output folder> [palette]
//       converts a MUGEN character into a CherryForge fighter (fighter.json + PNG frames)

if (args.Length >= 3 && args[0] == "import-mugen")
{
    int palette = args.Length >= 4 && int.TryParse(args[3], out int p) ? p : 1;
    return ImportMugen(args[1], args[2], palette);
}

Console.WriteLine("CherryForge tools");
Console.WriteLine();
Console.WriteLine("  import-mugen <character.def> <output folder> [palette]");
Console.WriteLine("      Converts a MUGEN character into a CherryForge fighter.");
Console.WriteLine("      Example: import-mugen content/chars/kfm/kfm.def content/fighters/kfm");
return 1;

static int ImportMugen(string defPath, string outputFolder, int palette)
{
    if (!File.Exists(defPath))
    {
        Console.Error.WriteLine($"Can't find {defPath}");
        return 1;
    }

    Console.WriteLine($"Importing {defPath} with palette {palette}...");
    MugenImporter.Import(defPath, outputFolder, palette);

    // load it straight back so a broken export shows up now rather than in the game
    var fighter = Character.Load(Path.Combine(outputFolder, NativeCharacterLoader.FileName));
    int frames = Directory.GetFiles(Path.Combine(outputFolder, "sprites"), "*.png").Length;

    Console.WriteLine($"Done: {fighter.DisplayName} - {frames} frames, {fighter.Animations.Count} animations, " +
                      $"{fighter.States.Count} moves, {fighter.SpecialMoves.Count} specials");
    Console.WriteLine($"Saved to {Path.GetFullPath(outputFolder)}");
    return 0;
}
