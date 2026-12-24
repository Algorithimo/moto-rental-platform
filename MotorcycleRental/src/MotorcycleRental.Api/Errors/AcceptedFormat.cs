namespace MotorcycleRental.Api.Errors
{
    /// <summary>What a person is told when a value cannot be read: what is accepted, in words that name no class.</summary>
    public static class AcceptedFormat
    {
        public static string Of(Type type)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;

            if (type.IsEnum) return $"Must be one of: {string.Join(", ", Enum.GetNames(type))}";
            if (type == typeof(DateTime)) return "Must be a date in the format yyyy-MM-dd, for example 2026-12-31";
            if (type == typeof(Guid)) return "Must be an id in the format 3fa85f64-5717-4562-b3fc-2c963f66afa6";
            if (type == typeof(int)) return "Must be a whole number";
            if (type == typeof(string)) return "Must be a text";

            return "The value is not in the accepted format";
        }
    }
}
