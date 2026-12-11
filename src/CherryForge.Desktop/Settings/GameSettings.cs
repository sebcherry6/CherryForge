using System.Text.Json;
using CherryForge.Core.Fight;

namespace CherryForge.Desktop.Settings;

// The player's own settings, kept between games in their app data folder
// (%AppData%\CherryForge\settings.json on Windows, ~/.config/CherryForge on Linux and macOS).
public sealed class GameSettings
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    // Gore off swaps the most graphic Meltdown frames for their clean versions.
    // It only changes what gets drawn, so it's safe to differ between two players online.
    public bool Gore { get; set; } = true;

    // volumes, 0-10
    public int MusicVolume { get; set; } = 7;
    public int SoundVolume { get; set; } = 8;

    // The Protocol: how many chapters you've finished, which sets how far the menu lets you jump in
    public int StoryChaptersDone { get; set; }

    // the chapter last picked on the menu
    public int StoryChapter { get; set; }

    // how good the CPU is, everywhere the CPU fights (Grudge Match, Watch and the story)
    public CpuLevel Difficulty { get; set; } = CpuLevel.Normal;

    // Live Fire: Epic Online Services (online, crossplay) or a room server (your own network), the room
    // server's address, and the name the other player sees
    public LiveFireNetwork LiveFireNetwork { get; set; } = LiveFireNetwork.Epic;
    public string LiveFireServer { get; set; } = "http://localhost:5180";
    public string PlayerName { get; set; } = "Fighter";

    // your online record (Epic keeps the real one; this is the copy on this PC, and the only one with a
    // room server)
    public int OnlineWins { get; set; }
    public int OnlineLosses { get; set; }
    public int OnlineRating { get; set; } = CherryForge.Net.Rating.Start;

    // Simple inputs: Forge + a direction does the specials, for each player
    public bool P1SimpleInputs { get; set; }
    public bool P2SimpleInputs { get; set; }

    // Survival Circuit: the best score with each fighter, and which fighters have beaten Crucible
    public Dictionary<string, int> SurvivalBest { get; set; } = new();
    public List<string> SurvivalCleared { get; set; } = new();

    // Keeps a finished (or abandoned) climb. Returns true if it's a new best for that fighter.
    public bool RecordSurvival(string fighter, int score, bool cleared)
    {
        bool best = score > SurvivalBest.GetValueOrDefault(fighter);
        if (best)
            SurvivalBest[fighter] = score;
        if (cleared && !SurvivalCleared.Contains(fighter))
            SurvivalCleared.Add(fighter);
        Save();
        return best;
    }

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

public enum LiveFireNetwork
{
    Epic,
    RoomServer
}
