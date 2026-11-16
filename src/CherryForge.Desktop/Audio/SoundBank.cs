using Microsoft.Xna.Framework.Audio;

namespace CherryForge.Desktop.Audio;

// Loads every .wav in content/sounds by file name ("hit_light.wav" -> "hit_light").
// If the machine has no audio device the game just runs silently.
public sealed class SoundBank : IDisposable
{
    private readonly Dictionary<string, SoundEffect> _sounds = new(StringComparer.OrdinalIgnoreCase);

    public static SoundBank Load(string folder)
    {
        var bank = new SoundBank();
        if (!Directory.Exists(folder))
            return bank;

        foreach (var file in Directory.GetFiles(folder, "*.wav"))
        {
            try
            {
                using var stream = File.OpenRead(file);
                bank._sounds[Path.GetFileNameWithoutExtension(file)] = SoundEffect.FromStream(stream);
            }
            catch (NoAudioHardwareException)
            {
                return bank;
            }
            catch (Exception)
            {
                // a broken file shouldn't stop the game, it just won't play
            }
        }

        return bank;
    }

    public void Play(string name, float volume = 0.8f, float pitch = 0f)
    {
        if (!_sounds.TryGetValue(name, out var sound))
            return;

        try
        {
            sound.Play(volume, pitch, 0f);
        }
        catch (Exception)
        {
            // too many sounds at once or the audio device went away - not worth crashing over
        }
    }

    public void Dispose()
    {
        foreach (var sound in _sounds.Values)
            sound.Dispose();
        _sounds.Clear();
    }
}
