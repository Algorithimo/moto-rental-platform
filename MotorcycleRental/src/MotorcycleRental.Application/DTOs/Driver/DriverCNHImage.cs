namespace MotorcycleRental.Application.DTOs.Driver
{
    /// <summary>The photo of the licence of a driver, whole, with the media type of its format.</summary>
    public record DriverCNHImage(byte[] Content, string ContentType);
}
