namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>Polls until something is true, and fails with a message when the time is over. No fixed waits.</summary>
public static class Eventually
{
    public static async Task TrueAsync(Func<Task<bool>> check, string what, int timeoutSeconds = 20)
    {
        var deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
        while (true)
        {
            if (await check()) return;
            if (DateTime.UtcNow > deadline) Assert.Fail($"Not true after {timeoutSeconds} s: {what}");
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
    }
}
