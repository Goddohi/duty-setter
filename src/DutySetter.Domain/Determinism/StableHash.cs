using System.Text;

namespace DutySetter.Domain.Determinism;

public static class StableHash
{
    public static ulong Compute(string value)
    {
        ulong hash = 14695981039346656037;
        foreach (var b in Encoding.UTF8.GetBytes(value)) hash = unchecked((hash ^ b) * 1099511628211);
        return hash;
    }
    public static string Hex(string value) => Compute(value).ToString("x16", System.Globalization.CultureInfo.InvariantCulture);
}
