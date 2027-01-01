namespace MotorcycleRental.Application.DTOs.Motorcycle
{
    /// <summary>The new plate of a motorcycle.</summary>
    /// <param name="Plate">The plate, as ABC1234 or ABC1D23, in any case and with or without spaces around it; it is kept in capital letters. It belongs to one motorcycle only.</param>
    public record UpdateMotorcyclePlateRequest(
        string Plate
    );
}
