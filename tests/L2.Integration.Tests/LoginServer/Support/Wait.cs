namespace L2.Integration.Tests.LoginServer.Support;

/// <summary>Polls a condition on real time. The link and the listeners run on their own threads, so the tests wait for them.</summary>
internal static class Wait
{
    public static async Task UntilAsync(Func<bool> condition, string description)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException($"Timed out waiting for {description}.");
            }

            await Task.Delay(20);
        }
    }
}
