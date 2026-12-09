namespace DutySetter.Engine;

// SplitMix64: fixed integer operations; no process-dependent hash or System.Random.
public sealed class Prng(int seed)
{
    private ulong state = unchecked((ulong)(long)seed);
    public ulong Next()
    {
        var z = state += 0x9e3779b97f4a7c15UL;
        z = (z ^ (z >> 30)) * 0xbf58476d1ce4e5b9UL;
        z = (z ^ (z >> 27)) * 0x94d049bb133111ebUL;
        return z ^ (z >> 31);
    }
    public int Next(int exclusiveMax) => exclusiveMax > 0 ? (int)(Next() % (ulong)exclusiveMax) : throw new ArgumentOutOfRangeException(nameof(exclusiveMax));
}
