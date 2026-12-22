namespace MotorcycleRental.Application.DTOs.Rental
{
    public record ProcessReturnRequest(
        DateTime? ReturnDate
    );
}