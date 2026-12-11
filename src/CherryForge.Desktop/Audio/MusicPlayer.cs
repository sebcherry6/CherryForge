using Microsoft.Xna.Framework.Audio;
using NVorbis;

namespace CherryForge.Desktop.Audio;

// The music: .ogg files in content/music, streamed (decoded a little at a time with NVorbis, which comes
// with MonoGame) rather than loaded whole. Screens just say which track they want; changing track
// crossfades, and Duck dips the music for a moment (under a Heartfire, say).
//
//   menu.ogg              every menu
//   <arena id>.ogg        that arena's fights (fight.ogg for any arena without its own)
//   victory.ogg           the end of a fight - played once, not looped
//
// Any of them can be swapped for a real recording with the same name. No audio device, or a missing file,
// just means silence.
public sealed class MusicPlayer : IDisposable
{
    private const float FadeSeconds = 0.8f;

    private readonly string _folder;
    private readonly List<MusicStream> _playing = new();
    private string? _wanted;
    private bool _broken;
    private float _duck = 1f;
    private float _duckTime;

    public MusicPlayer(string folder) => _folder = folder;

    // 0-1, from the settings
    public float Volume { get; set; } = 0.7f;

    public bool Has(string track) => File.Exists(PathOf(track));

    private string PathOf(string track) => Path.Combine(_folder, track + ".ogg");

    // what should be playing now; the same track again carries on where it is
    public void Want(string? track, bool loop = true)
    {
        if (track == _wanted || _broken)
            return;
        _wanted = track;
        foreach (var old in _playing)
            old.Target = 0f;
        if (track == null || !Has(track))
            return;
        try
        {
            _playing.Add(new MusicStream(PathOf(track), loop) { Gain = _playing.Count == 0 ? 1f : 0f, Target = 1f });
        }
        catch (NoAudioHardwareException)
        {
            _broken = true;
        }
        catch (Exception)
        {
            // a broken file just doesn't play
        }
    }

    // dips the music for a moment
    public void Duck(float seconds, float to = 0.35f)
    {
        _duck = Math.Min(_duck, to);
        _duckTime = Math.Max(_duckTime, seconds);
    }

    // once a tick
    public void Update(float seconds)
    {
        if (_duckTime > 0)
            _duckTime -= seconds;
        else
            _duck = Math.Min(1f, _duck + seconds / FadeSeconds);

        float step = seconds / FadeSeconds;
        for (int i = _playing.Count - 1; i >= 0; i--)
        {
            var stream = _playing[i];
            stream.Gain = stream.Gain < stream.Target ? Math.Min(stream.Target, stream.Gain + step) : Math.Max(stream.Target, stream.Gain - step);
            if ((stream.Gain <= 0 && stream.Target <= 0) || stream.Finished)
            {
                stream.Dispose();
                _playing.RemoveAt(i);
                continue;
            }
            stream.Update(Volume * _duck);
        }
    }

    public void Dispose()
    {
        foreach (var stream in _playing)
            stream.Dispose();
        _playing.Clear();
    }

    // one track being decoded and fed to the sound card
    private sealed class MusicStream : IDisposable
    {
        private const int FramesPerBuffer = 4096;
        private const int BuffersAhead = 4;

        private readonly VorbisReader _reader;
        private readonly DynamicSoundEffectInstance _sound;
        private readonly bool _loop;
        private readonly float[] _floats;
        private readonly byte[] _bytes;
        private bool _ended;

        public MusicStream(string path, bool loop)
        {
            _reader = new VorbisReader(path);
            _loop = loop;
            var channels = _reader.Channels == 1 ? AudioChannels.Mono : AudioChannels.Stereo;
            _sound = new DynamicSoundEffectInstance(_reader.SampleRate, channels);
            _floats = new float[FramesPerBuffer * _reader.Channels];
            _bytes = new byte[_floats.Length * 2];
            _sound.Volume = 0f;
        }

        public float Gain { get; set; }
        public float Target { get; set; }
        public bool Finished => _ended && _sound.PendingBufferCount == 0;

        public void Update(float volume)
        {
            _sound.Volume = Math.Clamp(Gain * volume, 0f, 1f);
            while (!_ended && _sound.PendingBufferCount < BuffersAhead)
                Feed();
            if (_sound.State != SoundState.Playing && !_ended)
                _sound.Play();
        }

        // decodes the next chunk, going back to the start at the end if it loops
        private void Feed()
        {
            int filled = 0;
            bool rewound = false;
            while (filled < _floats.Length)
            {
                int read = _reader.ReadSamples(_floats, filled, _floats.Length - filled);
                filled += read;
                if (read > 0)
                {
                    rewound = false;
                    continue;
                }
                // the end: stop, or go round again (twice in a row with nothing means an empty file)
                if (!_loop || rewound)
                {
                    _ended = true;
                    break;
                }
                _reader.SeekTo(0L, SeekOrigin.Begin);
                rewound = true;
            }
            if (filled == 0)
                return;
            for (int i = 0; i < filled; i++)
            {
                short sample = (short)(Math.Clamp(_floats[i], -1f, 1f) * short.MaxValue);
                _bytes[i * 2] = (byte)sample;
                _bytes[i * 2 + 1] = (byte)(sample >> 8);
            }
            _sound.SubmitBuffer(_bytes, 0, filled * 2);
        }

        public void Dispose()
        {
            try
            {
                _sound.Stop();
            }
            catch (Exception)
            {
            }
            _sound.Dispose();
            _reader.Dispose();
        }
    }
}
