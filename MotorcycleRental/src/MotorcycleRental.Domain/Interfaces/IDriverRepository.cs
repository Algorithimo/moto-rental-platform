using MotorcycleRental.Domain.Entities;

namespace MotorcycleRental.Domain.Interfaces
{
    /// <remarks>A driver read by id or by identifier comes with none of its rentals (#255).</remarks>
    public interface IDriverRepository : IBaseRepository<Driver>
    {
        /// <summary>Whether this person of the identity provider is a driver, asked of the database and never of what is in memory.</summary>
        Task<bool> ExistsBySubjectAsync(string subject);
        Task<bool> ExistsByCNPJAsync(string cnpj);
        Task<bool> ExistsByCNHAsync(string cnhNumber);
        Task<Driver?> GetBySubjectAsync(string subject);
        Task<Driver?> GetByIdentifierAsync(string identifier);
    }
}
