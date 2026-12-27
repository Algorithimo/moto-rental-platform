namespace MotorcycleRental.Domain.ValueObjects
{
    /// <summary>
    /// The formats accepted for the licence photo, stated here only. The format is read from the extension of the
    /// name sent; the content of the file is not looked at (#24).
    /// </summary>
    public static class LicencePhotoFormats
    {
        private static readonly string[] Accepted = ["PNG", "BMP"];

        /// <summary>For whoever tells them before a photo is sent.</summary>
        public static IReadOnlyList<string> Names => Accepted;

        public static string Refusal => $"Invalid image format. Only {string.Join(" and ", Accepted)} are allowed";

        public static bool Accept(string fileName)
        {
            var extension = Path.GetExtension(fileName).TrimStart('.');
            return Accepted.Contains(extension, StringComparer.OrdinalIgnoreCase);
        }
    }
}
