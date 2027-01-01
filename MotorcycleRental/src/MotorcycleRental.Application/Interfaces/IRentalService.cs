using MotorcycleRental.Application.Common;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Application.DTOs.Rental;

namespace MotorcycleRental.Application.Interfaces
{
    /// <remarks>A rental, or a driver, whom the caller may not read, or change, answers as one that does not exist (D150).</remarks>
    public interface IRentalService
    {
        Task<ApiResponse<RentalResponse>> CreateAsync(CreateRentalRequest request, Caller caller);
        Task<ApiResponse<RentalResponse>> GetByIdAsync(Guid id, Caller caller);
        Task<ApiResponse<RentalReturnSimulationResponse>> SimulateReturnAsync(Guid id, SimulateReturnRequest request, Caller caller);
        Task<ApiResponse<RentalResponse>> ProcessReturnAsync(Guid id, ProcessReturnRequest request, Caller caller);
        Task<ApiResponse<PagedResult<RentalResponse>>> GetByDriverIdAsync(Guid driverId, PageRequest request, Caller caller);
        Task<ApiResponse<IEnumerable<RentalPlanResponse>>> GetPlansAsync();
    }
}
