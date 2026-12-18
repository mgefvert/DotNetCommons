using System.Numerics;

namespace DotNetCommons.Numerics;

/// <summary>
/// Deterministic PCG32 pseudorandom number generator.
/// Not suitable for cryptographic purposes.
/// </summary>
public class Pcg32Randomizer
{
    private ulong _state;
    private readonly ulong _increment;

    private const ulong Multiplier = 6364136223846793005UL;

    public Pcg32Randomizer(ulong seed, ulong stream = 54)
    {
        _increment = (stream << 1) | 1;
        _state = 0;

        NextUInt32();
        _state = unchecked(_state + seed);
        NextUInt32();
    }

    public uint NextUInt32()
    {
        ulong state = _state;
        _state = unchecked(state * Multiplier + _increment);

        uint x = unchecked((uint)(((state >> 18) ^ state) >> 27));
        int rotation = (int)(state >> 59);

        return BitOperations.RotateRight(x, rotation);
    }

    public int Next(int maxValue) => Next(0, maxValue);

    public int Next(int minValue, int maxValue)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxValue, minValue);

        uint range = (uint)((long)maxValue - minValue);
        uint threshold = unchecked(0U - range) % range;

        uint value;
        do
        {
            value = NextUInt32();
        }
        while (value < threshold);

        return (int)(minValue + (long)(value % range));
    }

    public double NextDouble()
    {
        return NextUInt32() / 4294967296.0;
    }
}