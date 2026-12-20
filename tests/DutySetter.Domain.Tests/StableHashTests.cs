using DutySetter.Domain.Determinism;
using Xunit.Abstractions;

namespace DutySetter.Domain.Tests;

public class StableHashTests(ITestOutputHelper output)
{
    [Theory] [InlineData("","cbf29ce484222325")] [InlineData("a","af63dc4c8601ec8c")] [InlineData("hello","a430d84680aabd0b")]
    public void PublishedFnv1aVectors(string value,string expected)
    {
        var actual=StableHash.Hex(value); output.WriteLine("HASH "+value+"="+actual); Assert.Equal(expected,actual);
    }
}
