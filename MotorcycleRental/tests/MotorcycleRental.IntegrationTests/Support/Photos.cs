namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>Contents of a licence photo of each accepted format; the content is checked, so made-up bytes are refused (#24).</summary>
internal static class Photos
{
    /// <summary>A whole image of one pixel.</summary>
    public static byte[] Png => Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

    /// <summary>A whole image of one pixel, with the header of 40 bytes.</summary>
    public static byte[] Bmp => Convert.FromHexString(
        "424D3A0000000000000036000000" + "28000000010000000100000001001800000000000400000000000000000000000000000000000000" + "FFFFFF00");

    /// <summary>The start and the end of a JPEG, with no image between them: nothing here decodes a photo.</summary>
    public static byte[] Jpeg => Convert.FromHexString("FFD8FFE000104A46494600010100000100010000FFD9");
}
