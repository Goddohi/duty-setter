namespace DutySetter.Engine;
// Step 1 transport probe only; no scheduling rules are implemented.
public static class BackgroundProbe
{
    public static long Run(int rounds, CancellationToken cancellationToken)
    {
        long value = 17;
        for (var i = 0; i < rounds; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var j = 0; j < 10000; j++) value = unchecked(value * 31 + j);
        }
        return value;
    }
}
