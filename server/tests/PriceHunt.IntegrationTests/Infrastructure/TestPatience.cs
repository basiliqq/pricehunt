namespace PriceHunt.IntegrationTests.Infrastructure;

internal static class TestPatience
{
    /// <summary>
    /// How long a test waits for something that should happen almost at once. Generous on purpose:
    /// it only matters when something is broken, and then it turns a hang into a clear failure.
    /// </summary>
    public static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);
}
