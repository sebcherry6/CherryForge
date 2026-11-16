namespace CherryForge.Core.Fight;

// FNV-1a hash of the fight state. Two machines running the same match compare these every so often -
// if they ever differ, the games have drifted apart (a desync).
// .NET's HashCode can't be used for this: it's randomised per process on purpose.
public struct StateHash
{
    private const uint OffsetBasis = 2166136261;
    private const uint Prime = 16777619;

    private uint _value;
    private bool _started;

    public uint Value => _started ? _value : OffsetBasis;

    public void Add(int number)
    {
        if (!_started)
        {
            _value = OffsetBasis;
            _started = true;
        }

        // feed the four bytes in one at a time
        for (int shift = 0; shift < 32; shift += 8)
        {
            _value ^= (uint)(number >> shift) & 0xFF;
            _value *= Prime;
        }
    }

    public void Add(bool flag) => Add(flag ? 1 : 0);
}
