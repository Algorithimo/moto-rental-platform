namespace MotorcycleRental.Application.DTOs.Motorcycle
{
    /// <summary>A list of motorcycles, whole: it has no pages.</summary>
    /// <param name="Motorcycles">The motorcycles found; empty when there is none.</param>
    /// <param name="TotalCount">How many motorcycles are in the list.</param>
    public record MotorcycleListResponse(
        IEnumerable<MotorcycleResponse> Motorcycles,
        int TotalCount
    );
}