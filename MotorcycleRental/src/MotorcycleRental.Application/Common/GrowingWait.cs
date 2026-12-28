namespace MotorcycleRental.Application.Common
{
    /// <summary>The pace of what is tried again without a limit of attempts.</summary>
    public static class GrowingWait
    {
        /// <summary>The wait after this many failures in a row: the first one, doubled at each failure after it, up to the ceiling.</summary>
        public static TimeSpan After(int failures, TimeSpan first, TimeSpan ceiling)
        {
            // As a number: far past the ceiling the doubling no longer fits a TimeSpan
            var seconds = first.TotalSeconds * Math.Pow(2, failures - 1);
            return seconds < ceiling.TotalSeconds ? TimeSpan.FromSeconds(seconds) : ceiling;
        }
    }
}
