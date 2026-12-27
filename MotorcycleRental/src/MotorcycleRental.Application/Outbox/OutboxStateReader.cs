using MotorcycleRental.Domain.Interfaces;

namespace MotorcycleRental.Application.Outbox
{
    /// <summary>Reads how late the outbox is now. It works whether or not anything is sending.</summary>
    public class OutboxStateReader
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly TimeProvider _clock;

        public OutboxStateReader(IUnitOfWork unitOfWork, TimeProvider clock)
        {
            _unitOfWork = unitOfWork;
            _clock = clock;
        }

        public async Task<OutboxState> ReadAsync(CancellationToken cancellationToken = default) =>
            OutboxState.From(await _unitOfWork.Outbox.ReadLineAsync(cancellationToken), _clock);
    }
}
