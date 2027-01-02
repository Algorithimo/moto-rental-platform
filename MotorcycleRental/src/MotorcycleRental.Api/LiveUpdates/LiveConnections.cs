namespace MotorcycleRental.Api.LiveUpdates
{
    /// <summary>How many screens this instance has open: with none, nobody reads the table of changes.</summary>
    public sealed class LiveConnections
    {
        private int _count;

        public int Count => Volatile.Read(ref _count);

        public void Opened() => Interlocked.Increment(ref _count);

        public void Closed() => Interlocked.Decrement(ref _count);
    }
}
