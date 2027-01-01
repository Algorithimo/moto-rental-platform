using MotorcycleRental.Application.Common;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Application.DTOs.Driver;

namespace MotorcycleRental.Application.Interfaces
{
    /// <remarks>A driver whom the caller may not read, or change, answers as one that does not exist (D150).</remarks>
    public interface IDriverService
    {
        Task<ApiResponse<DriverResponse>> CreateAsync(CreateDriverRequest request, Caller caller);
        Task<ApiResponse<DriverResponse>> GetOwnAsync(Caller caller);
        Task<ApiResponse<DriverResponse>> GetByIdAsync(Guid id, Caller caller);
        Task<ApiResponse<DriverResponse>> GetByIdentifierAsync(string identifier, Caller caller);
        Task<ApiResponse<DriverResponse>> UpdateCNHImageAsync(Guid id, UpdateDriverCNHImageRequest request, Caller caller);
        Task<ApiResponse<DriverCNHImage>> GetCNHImageAsync(Guid id, Caller caller);
    }
}
