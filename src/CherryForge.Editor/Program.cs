using CherryForge.Editor;

// cherryforge-editor [fighter folder or fighter.json]
// With no path it opens the first fighter in the repo's content/fighters folder.
var fighter = FighterFinder.Find(args);
if (fighter == null)
{
    Console.Error.WriteLine("No fighter to edit. Give me a folder with a fighter.json in it, or convert Kung Fu Man first:");
    Console.Error.WriteLine("  dotnet run --project src/CherryForge.Tools -- import-mugen content/chars/kfm/kfm.def content/fighters/kfm");
    return 1;
}

Console.WriteLine($"Editing {fighter}");
using var game = new EditorGame(fighter);
game.Run();
return 0;
