using System.Globalization;

namespace CherryForge.Core.Numerics;

// A 16.16 fixed-point number: an int where the low 16 bits are the fraction.
//
// Every bit of fight maths (positions, speeds, gravity, friction, hit boxes) uses this instead of
// float, so two machines given the same inputs always end up with exactly the same numbers.
// Floats can round slightly differently between CPUs, browsers and compilers, and for rollback
// netcode even one bit of difference makes the two games drift apart (a "desync").
//
// Range is about -32768 to 32767 with a precision of 1/65536 - plenty for a 320x240 stage.
public readonly struct Fix : IEquatable<Fix>, IComparable<Fix>
{
    public const int FractionBits = 16;
    private const int OneRaw = 1 << FractionBits;

    public static readonly Fix Zero = new(0);
    public static readonly Fix One = new(OneRaw);
    public static readonly Fix Half = new(OneRaw / 2);

    // the actual stored value - also what gets hashed for desync checks
    public int Raw { get; }

    private Fix(int raw) => Raw = raw;

    public static Fix FromRaw(int raw) => new(raw);

    // Only for turning data loaded from files into Fix. The same float always rounds to the same Fix,
    // so this is safe - just never do maths in float and convert the result mid-fight.
    public static Fix FromFloat(float value) => new((int)MathF.Round(value * OneRaw));

    // parses "2.4" or "-8.4" without touching float at all
    public static Fix Parse(string text) =>
        new((int)Math.Round(decimal.Parse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture) * OneRaw));

    // for drawing only
    public float ToFloat() => Raw / (float)OneRaw;

    // rounds down, like (int)Math.Floor
    public int ToInt() => Raw >> FractionBits;

    public static implicit operator Fix(int value) => new(value << FractionBits);

    public static Fix operator +(Fix a, Fix b) => new(a.Raw + b.Raw);
    public static Fix operator -(Fix a, Fix b) => new(a.Raw - b.Raw);
    public static Fix operator -(Fix a) => new(-a.Raw);

    // multiply in 64 bits so the intermediate result can't overflow
    public static Fix operator *(Fix a, Fix b) => new((int)(((long)a.Raw * b.Raw) >> FractionBits));
    public static Fix operator /(Fix a, Fix b) => new((int)(((long)a.Raw << FractionBits) / b.Raw));

    public static bool operator ==(Fix a, Fix b) => a.Raw == b.Raw;
    public static bool operator !=(Fix a, Fix b) => a.Raw != b.Raw;
    public static bool operator <(Fix a, Fix b) => a.Raw < b.Raw;
    public static bool operator >(Fix a, Fix b) => a.Raw > b.Raw;
    public static bool operator <=(Fix a, Fix b) => a.Raw <= b.Raw;
    public static bool operator >=(Fix a, Fix b) => a.Raw >= b.Raw;

    public static Fix Abs(Fix value) => value.Raw < 0 ? new(-value.Raw) : value;
    public static Fix Min(Fix a, Fix b) => a.Raw <= b.Raw ? a : b;
    public static Fix Max(Fix a, Fix b) => a.Raw >= b.Raw ? a : b;
    public static Fix Clamp(Fix value, Fix min, Fix max) => value < min ? min : value > max ? max : value;
    public static int Sign(Fix value) => value.Raw > 0 ? 1 : value.Raw < 0 ? -1 : 0;

    public bool Equals(Fix other) => Raw == other.Raw;
    public override bool Equals(object? obj) => obj is Fix other && Raw == other.Raw;
    public override int GetHashCode() => Raw;
    public int CompareTo(Fix other) => Raw.CompareTo(other.Raw);

    public override string ToString() => ToFloat().ToString("0.###", CultureInfo.InvariantCulture);
}
