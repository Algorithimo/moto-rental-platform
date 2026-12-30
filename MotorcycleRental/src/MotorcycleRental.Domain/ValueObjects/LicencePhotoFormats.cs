using System.Buffers.Binary;

namespace MotorcycleRental.Domain.ValueObjects
{
    /// <summary>
    /// The formats accepted for the licence photo, stated here only. A photo is accepted when the extension of its name
    /// and the first bytes of its content are of the same format.
    /// </summary>
    public static class LicencePhotoFormats
    {
        private sealed record Format(string Name, string[] Extensions, string MediaType, Func<ReadOnlySpan<byte>, bool> StartsIn);

        private static readonly Format[] Accepted =
        [
            new("PNG", [".png"], "image/png", start => start.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])),
            new("BMP", [".bmp"], "image/bmp", IsBmp),
            new("JPEG", [".jpg", ".jpeg"], "image/jpeg", start => start.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])),
        ];

        /// <summary>How many of the first bytes are enough to tell any of the formats.</summary>
        public const int SignatureBytes = 18;

        /// <summary>The names of the formats in a sentence, with the word given before the last one.</summary>
        public static string Listed(string lastWord) =>
            $"{string.Join(", ", Accepted[..^1].Select(format => format.Name))} {lastWord} {Accepted[^1].Name}";

        public static string Refusal => $"Invalid image format. Only {Listed("and")} are allowed";

        /// <param name="fileName">The name sent, read only for its extension.</param>
        /// <param name="start">The first <see cref="SignatureBytes"/> bytes of the content, or all of it when it is shorter.</param>
        public static bool Accept(string fileName, ReadOnlySpan<byte> start) => FormatOf(fileName)?.StartsIn(start) ?? false;

        /// <summary>The media type of a photo that was accepted, from its name.</summary>
        public static string MediaTypeOf(string fileName) => FormatOf(fileName)?.MediaType
            ?? throw new ArgumentException("The name is not of an accepted format", nameof(fileName));

        private static Format? FormatOf(string fileName) =>
            Accepted.FirstOrDefault(format => format.Extensions.Contains(Path.GetExtension(fileName), StringComparer.OrdinalIgnoreCase));

        /// <summary>The two letters alone are the start of ordinary text, so the size of the header must be one that exists.</summary>
        private static bool IsBmp(ReadOnlySpan<byte> start) => start.Length >= SignatureBytes && start.StartsWith("BM"u8)
            && BinaryPrimitives.ReadInt32LittleEndian(start[14..]) is 12 or 40 or 52 or 56 or 64 or 108 or 124;
    }
}
