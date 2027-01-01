using MotorcycleRental.Domain.Events;

namespace MotorcycleRental.Domain.Interfaces
{
    public interface IMotorcycleEventRepository : IBaseRepository<MotorcycleEvent>
    {
        Task<bool> ExistsBySourceEventIdAsync(Guid sourceEventId);
        Task<(IReadOnlyList<MotorcycleEvent> Items, int Total)> GetPageNewestFirstAsync(int page, int pageSize);
    }
}
