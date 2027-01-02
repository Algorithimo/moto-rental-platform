namespace MotorcycleRental.Domain.Interfaces
{
    public interface IUnitOfWork : IDisposable
    {
        IMotorcycleRepository Motorcycles { get; }
        IDriverRepository Drivers { get; }
        IRentalRepository Rentals { get; }
        IMotorcycleEventRepository MotorcycleEvents { get; }
        IOutboxRepository Outbox { get; }
        IPaymentRepository Payments { get; }
        ILiveChangeRepository LiveChanges { get; }

        Task<int> CommitAsync();

        /// <summary>Forgets every change not yet committed, so an attempt tried again starts clean.</summary>
        void DiscardChanges();
    }
}
