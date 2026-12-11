using Microsoft.Xna.Framework.Audio;

namespace CherryForge.Desktop.Audio;

// Every sound effect, loaded from .wav files by name.
//
//   content/sounds/hit_light_1.wav, hit_light_2.wav ...   variations of "hit_light" - one is picked at random
//                                                          each time, with a touch of pitch drift, so repeated
//                                                          hits don't sound like a machine gun
//   content/fighters/<id>/sounds/hit_heavy.wav             that fighter's own version, used instead of the
//                                                          shared one whenever it's their sound
//
// If the machine has no audio device the game just runs silently.
public sealed class SoundBank : IDisposable
{
    private readonly Dictionary<string, List<SoundEffect>> _sounds = new(StringComparer.OrdinalIgnoreCase);
    private readonly Random _random = new(4242);

    // 0-1, from the settings
    public float Volume { get; set; } = 0.8f;

    public static SoundBank Load(string folder, IEnumerable<(string Fighter, string Folder)>? fighters = null)
    {
        var bank = new SoundBank();
        if (!bank.LoadFolder(folder, prefix: ""))
            return bank; // no audio device
        foreach (var (fighter, fighterFolder) in fighters ?? Array.Empty<(string, string)>())
            bank.LoadFolder(fighterFolder, prefix: fighter + "/");
        return bank;
    }

    // false if there's no audio device at all
    private bool LoadFolder(string folder, string prefix)
    {
        if (!Directory.Exists(folder))
            return true;
        foreach (var file in Directory.GetFiles(folder, "*.wav").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                using var stream = File.OpenRead(file);
                var sound = SoundEffect.FromStream(stream);
                string name = prefix + BaseName(Path.GetFileNameWithoutExtension(file));
                if (!_sounds.TryGetValue(name, out var variations))
                    _sounds[name] = variations = new List<SoundEffect>();
                variations.Add(sound);
            }
            catch (NoAudioHardwareException)
            {
                return false;
            }
            catch (Exception)
            {
                // a broken file shouldn't stop the game, it just won't play
            }
        }
        return true;
    }

    // "hit_light_2" -> "hit_light"; "ko" stays "ko"
    private static string BaseName(string file)
    {
        int underscore = file.LastIndexOf('_');
        return underscore > 0 && file[(underscore + 1)..].All(char.IsDigit) ? file[..underscore] : file;
    }

    public bool Has(string name) => _sounds.ContainsKey(name);

    // pan: -1 left to 1 right. fighter: whose sound it is, so their own version plays if they have one.
    public void Play(string name, float volume = 0.8f, float pitch = 0f, float pan = 0f, string? fighter = null)
    {
        if (Volume <= 0)
            return;
        if (!(fighter != null && _sounds.TryGetValue(fighter + "/" + name, out var variations))
            && !_sounds.TryGetValue(name, out variations))
            return;

        var sound = variations[_random.Next(variations.Count)];
        float drift = variations.Count > 1 ? (float)(_random.NextDouble() * 0.08 - 0.04) : 0f;
        try
        {
            sound.Play(Math.Clamp(volume * Volume, 0f, 1f), Math.Clamp(pitch + drift, -1f, 1f), Math.Clamp(pan, -1f, 1f));
        }
        catch (Exception)
        {
            // too many sounds at once or the audio device went away - not worth crashing over
        }
    }

    public void Dispose()
    {
        foreach (var sound in _sounds.Values.SelectMany(v => v))
            sound.Dispose();
        _sounds.Clear();
    }
}
