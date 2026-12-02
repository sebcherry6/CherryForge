using System.Text.Json;

namespace CherryForge.Desktop.Settings;

// The player's own settings, kept between games in their app data folder
// (%AppData%\CherryForge\settings.json on Windows, ~/.config/CherryForge on Linux and macOS).
public sealed class GameSettings
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    // Gore off swaps the most graphic Meltdown frames for their clean versions.
    // It only changes what gets drawn, so it's safe to differ between two players online.
    public bool Gore { get; set; } = true;

    // The Protocol: how many chapters you've finished, which sets how far the menu lets you jump in
    public int StoryChaptersDone { get; set; }

    // the chapter last picked on the menu
    public int StoryChapter { get; set; }

    public static string FilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CherryForge", "settings.json");

    // a missing or broken file just means the defaults - settings should never stop the game starting
    public static GameSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<GameSettings>(File.ReadAllText(FilePath), Options) ?? new GameSettings();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
        }
        return new GameSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Options));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // not being able to save a setting isn't worth crashing over
        }
    }
}
