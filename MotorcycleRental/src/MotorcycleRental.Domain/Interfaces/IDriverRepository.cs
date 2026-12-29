using MotorcycleRental.Domain.Entities;

namespace MotorcycleRental.Domain.Interfaces
{
    /// <remarks>A driver read by id or by identifier comes with none of its rentals (#255).</remarks>
    public interface IDriverRepository : IBaseRepository<Driver>
    {
        Task<bool> ExistsByCNPJAsync(string cnpj);
        Task<bool> ExistsByCNHAsync(string cnhNumber);
        Task<Driver?> GetByIdentifierAsync(string identifier);
    }
}