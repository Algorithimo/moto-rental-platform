namespace MotorcycleRental.Application.DTOs.Common
{
    /// <summary>What is wrong with one field of a request. The field is named as the property of the request is.</summary>
    public record FieldError(string Field, string Message);
}
