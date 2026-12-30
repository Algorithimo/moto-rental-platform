using MotorcycleRental.Application.Common;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Application.DTOs.Rental;

namespace MotorcycleRental.Application.Interfaces
{
    public interface IRentalService
    {
        Task<ApiResponse<RentalResponse>> CreateAsync(CreateRentalRequest request, Caller caller);
        Task<ApiResponse<RentalResponse>> GetByIdAsync(Guid id);
        Task<ApiResponse<RentalReturnSimulationResponse>> SimulateReturnAsync(Guid id, SimulateReturnRequest request);
        Task<ApiResponse<RentalResponse>> ProcessReturnAsync(Guid id, ProcessReturnRequest request);
        Task<ApiResponse<PagedResult<RentalResponse>>> GetByDriverIdAsync(Guid driverId, PageRequest request);
        Task<ApiResponse<IEnumerable<RentalPlanResponse>>> GetPlansAsync();
    }
}