namespace CherryForge.Core.Air;

// A full animation ("action") from an AIR file, e.g. action 0 is standing, 200 is a light punch.
// When the last frame finishes, playback jumps back to LoopStart (0 unless the file says Loopstart).
public sealed record AirAction(int Number, IReadOnlyList<AirFrame> Frames, int LoopStart)
{
    // total ticks for one play through, or -1 if a frame holds forever
    public int TotalTime => Frames.Any(f => f.Time < 0) ? -1 : Frames.Sum(f => f.Time);
}
