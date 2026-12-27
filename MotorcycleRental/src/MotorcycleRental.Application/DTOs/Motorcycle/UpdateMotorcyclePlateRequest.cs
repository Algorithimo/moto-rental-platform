namespace MotorcycleRental.Application.DTOs.Motorcycle
{
    /// <summary>The new plate of a motorcycle.</summary>
    /// <param name="Plate">The new plate, as ABC1234 or ABC1D23. It belongs to one motorcycle only.</param>
    public record UpdateMotorcyclePlateRequest(
        string Plate
    );
}