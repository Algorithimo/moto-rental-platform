namespace MotorcycleRental.IntegrationTests.Support;

public static class Together
{
    /// <summary>Starts every request before waiting for any, so they overlap.</summary>
    public static async Task<T[]> RunAsync<T>(IEnumerable<Func<Task<T>>> requests)
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var running = requests.Select(request => Task.Run(async () => { await gate.Task; return await request(); })).ToList();
        gate.SetResult();
        return await Task.WhenAll(running);
    }
}
