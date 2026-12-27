namespace MotorcycleRental.Infrastructure.Repositories
{
    internal static class LockWait
    {
        /// <summary>How long an operation on a motorcycle waits for another request, at each lock (ADR 0011).</summary>
        public const string Limit = "3s";
    }
}
