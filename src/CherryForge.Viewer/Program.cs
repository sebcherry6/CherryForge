using CherryForge.Viewer;

// Pass the path to an .sff file. With no path it opens the Forge Core stage from the content folder.
string path = args.Length > 0 ? args[0] : Path.Combine("content", "stages", "forge-core.sff");

if (!File.Exists(path))
{
    Console.WriteLine($"Can't find {path}");
    Console.WriteLine("Usage: dotnet run --project src/CherryForge.Viewer -- <path-to-sff>");
    return;
}

using var game = new ViewerGame(path);
game.Run();
