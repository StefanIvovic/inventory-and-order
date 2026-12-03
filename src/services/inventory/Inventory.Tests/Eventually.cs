namespace Inventory.Tests;

internal static class Eventually
{
    public static async Task TrueAsync(Func<Task<bool>> condition, string description, int seconds = 10)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(seconds);
        while (!await condition())
        {
            Assert.True(DateTimeOffset.UtcNow < deadline, $"Not true within {seconds} seconds: {description}");
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
    }
}
