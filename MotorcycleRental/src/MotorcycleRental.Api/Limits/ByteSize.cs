namespace MotorcycleRental.Api.Limits
{
    /// <summary>A size as a person reads it, the same in a refusal and in the document of the API: 1 MB is 1024 KB.</summary>
    public static class ByteSize
    {
        public static string InWords(long bytes) => bytes switch
        {
            >= 1024 * 1024 when bytes % (1024 * 1024) == 0 => $"{bytes / (1024 * 1024)} MB",
            >= 1024 when bytes % 1024 == 0 => $"{bytes / 1024} KB",
            _ => $"{bytes} bytes"
        };
    }
}
