using System.Text.Json;
using System.Text.Json.Serialization;

namespace MotorcycleRental.Api.Requests
{
    /// <summary>
    /// Reads a date of a request. One sent with an offset, as "2026-12-31T22:00:00-03:00", is a moment, and means the
    /// day it is in the time zone of the business; the reader of the framework takes the time zone of the machine.
    /// Any other is the day as written.
    /// </summary>
    public sealed class SentDateConverter(TimeZoneInfo businessZone) : JsonConverter<DateTime>
    {
        public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var date = reader.GetDateTime();

            // the framework marks as local what had an offset and nothing else ("Z" is marked as UTC)
            return date.Kind == DateTimeKind.Local
                ? TimeZoneInfo.ConvertTime(reader.GetDateTimeOffset(), businessZone).Date
                : date;
        }

        public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options) => writer.WriteStringValue(value);
    }
}
