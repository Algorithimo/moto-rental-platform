namespace MotorcycleRental.Application.Common
{
    /// <summary>Prepares a value that came from a request to be written to the log.</summary>
    public static class LogValue
    {
        private const char LineSeparator = (char)0x2028;
        private const char ParagraphSeparator = (char)0x2029;

        // the longest path the API serves is 477 characters as written: /api/drivers/by-identifier/ and 50 of 9 each
        private const int MaximumLength = 500;

        /// <summary>
        /// <see cref="Clean"/> for a value whose length the client chooses: its first characters only, marked when
        /// something was left out.
        /// </summary>
        public static string CleanAndCut(string value) =>
            value.Length <= MaximumLength ? Clean(value) : Clean(value[..MaximumLength]) + "...(cut)";

        /// <summary>
        /// Returns the value on one line: line breaks and other control characters become spaces,
        /// so the value cannot start a line that looks like another entry of the log.
        /// </summary>
        public static string Clean(string? value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            var oneLine = value.Replace("\r", " ").Replace("\n", " ");

            return string.Concat(oneLine.Select(c =>
                char.IsControl(c) || c == LineSeparator || c == ParagraphSeparator ? ' ' : c));
        }
    }
}
