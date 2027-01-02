using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Infrastructure.Data;
using Npgsql;

namespace MotorcycleRental.Infrastructure.Repositories
{
    public class UnitOfWork : IUnitOfWork
    {
        private readonly AppDbContext _context;
        private IMotorcycleRepository? _motorcycles;
        private IDriverRepository? _drivers;
        private IRentalRepository? _rentals;
        private IMotorcycleEventRepository? _motorcycleEvents;
        private IOutboxRepository? _outbox;
        private IPaymentRepository? _payments;
        private ILiveChangeRepository? _liveChanges;

        public UnitOfWork(AppDbContext context)
        {
            _context = context;
        }

        public IMotorcycleRepository Motorcycles =>
            _motorcycles ??= new MotorcycleRepository(_context);

        public IDriverRepository Drivers =>
            _drivers ??= new DriverRepository(_context);

        public IRentalRepository Rentals =>
            _rentals ??= new RentalRepository(_context);

        public IMotorcycleEventRepository MotorcycleEvents =>
            _motorcycleEvents ??= new MotorcycleEventRepository(_context);

        public IOutboxRepository Outbox =>
            _outbox ??= new OutboxRepository(_context);

        public IPaymentRepository Payments =>
            _payments ??= new PaymentRepository(_context);

        public ILiveChangeRepository LiveChanges =>
            _liveChanges ??= new LiveChangeRepository(_context);

        public async Task<int> CommitAsync()
        {
            try
            {
                return await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConcurrencyConflictException("The record was changed by another request");
            }
            catch (DbUpdateException ex) when (
                ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } violation
                && UniqueViolations.TryGetRefusal(violation.ConstraintName, out var refusal))
            {
                // Two requests passed the same check at the same moment; the unique index let one through.
                throw new BusinessRuleException(refusal.Code, refusal.Message);
            }
            catch (DbUpdateException ex) when (
                ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } violation
                && ForeignKeyViolations.For(violation.ConstraintName, deleting: ex.Entries.Any(e => e.State == EntityState.Deleted)) is { } conflict)
            {
                // A motorcycle was deleted and rented at the same moment; the foreign key let one through.
                throw conflict;
            }
            catch (InvalidOperationException ex) when (
                ex.InnerException is DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.LockNotAvailable } })
            {
                // The operations on a motorcycle have a limit for their waits, and the save can wait: for the same value
                // in a unique index, or for a row that a foreign key asks about. The provider wraps this one once more, because it counts it as a failure that can pass.
                throw new ConcurrencyConflictException("Another request held for too long what this one saves");
            }
        }

        public void DiscardChanges()
        {
            _context.ChangeTracker.Clear();
        }

        public void Dispose()
        {
            _context.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
