namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>
/// Polls until something is true, and fails with a message when the time is over. No fixed waits. What was seen is
/// asked only when the wait expires, and goes after the sentence.
/// </summary>
public static class Eventually
{
    public static async Task TrueAsync(Func<Task<bool>> check, string what, int timeoutSeconds = 20, Func<string>? seen = null)
    {
        var deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
        while (true)
        {
            if (await check()) return;
            if (DateTime.UtcNow > deadline) Assert.Fail($"Not true after {timeoutSeconds} s: {what}{(seen is null ? "" : Environment.NewLine + Read(seen))}");
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
    }

    private static string Read(Func<string> seen)
    {
        try
        {
            return seen();
        }
        catch (Exception ex)
        {
            return $"What was seen could not be read: {ex.GetType().Name}";
        }
    }
}
