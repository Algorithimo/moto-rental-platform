using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Domain.Interfaces;

namespace MotorcycleRental.UnitTests.Support;

// Small stand-ins for what sits outside the application in unit tests: repositories in memory,
// a retry that runs once. A member that no test needs throws, so a new use is noticed.

internal interface IFakeChangeTracking
{
    void Committed();
    void Discard();
}

internal abstract class FakeRepository<T> : IBaseRepository<T>, IFakeChangeTracking where T : BaseEntity
{
    public List<T> Items { get; } = [];

    // What was added and not yet committed, as the change tracker of the object mapper holds it.
    private readonly List<T> _uncommitted = [];

    /// <summary>What a question to the database sees: not what was added and not yet committed.</summary>
    protected IEnumerable<T> Stored => Items.Except(_uncommitted);

    public Task<T?> GetByIdAsync(Guid id) => Task.FromResult(Items.FirstOrDefault(x => x.Id == id));
    public Task<T> AddAsync(T entity) { Items.Add(entity); _uncommitted.Add(entity); return Task.FromResult(entity); }
    public Task UpdateAsync(T entity) => Task.CompletedTask;
    public Task DeleteAsync(T entity) { Items.Remove(entity); return Task.CompletedTask; }

    public void Committed() => _uncommitted.Clear();

    public void Discard()
    {
        foreach (var entity in _uncommitted) Items.Remove(entity);
        _uncommitted.Clear();
    }
}

internal sealed class FakeMotorcycles : FakeRepository<Motorcycle>, IMotorcycleRepository
{
    /// <summary>How many times the service asked whether a plate is taken.</summary>
    public int PlateChecks { get; private set; }

    public Task<bool> ExistsByPlateAsync(string plate)
    {
        PlateChecks++;
        return Task.FromResult(Items.Any(m => m.Plate.Value == plate));
    }

    public Task<(IReadOnlyList<Motorcycle> Items, int Total)> GetPageByPlateAsync(string? plateFilter, int page, int pageSize) => throw new NotSupportedException();
    public Task<(IReadOnlyList<Motorcycle> Items, int Total)> GetPageAvailableAsync(int page, int pageSize) => throw new NotSupportedException();
    public async Task<T> WithLockedAsync<T>(Guid id, Func<Motorcycle?, Task<T>> work) => await work(await GetByIdAsync(id));
    public async Task<T> WithLockedForRemovalAsync<T>(Guid id, Func<Motorcycle?, bool, Task<T>> work)
    {
        var motorcycle = await GetByIdAsync(id);
        return await work(motorcycle, motorcycle?.Rentals.Count > 0);
    }
}

internal sealed class FakeDrivers : FakeRepository<Driver>, IDriverRepository
{
    public Task<bool> ExistsBySubjectAsync(string subject) => Task.FromResult(Stored.Any(d => d.Subject == subject));
    public Task<bool> ExistsByCNPJAsync(string cnpj) => Task.FromResult(Items.Any(d => d.CNPJ.Value == cnpj));
    public Task<bool> ExistsByCNHAsync(string cnhNumber) => Task.FromResult(Items.Any(d => d.CNH.Number == cnhNumber));
    public Task<Driver?> GetBySubjectAsync(string subject) => Task.FromResult(Items.FirstOrDefault(d => d.Subject == subject));
    public Task<Driver?> GetByIdentifierAsync(string identifier) => Task.FromResult(Items.FirstOrDefault(d => d.Identifier == identifier));
}

internal sealed class FakeRentals(FakeDrivers drivers, FakeMotorcycles motorcycles) : FakeRepository<Rental>, IRentalRepository
{
    public Task<(IReadOnlyList<Rental> Items, int Total)> GetPageByDriverAsync(Guid driverId, int page, int pageSize) => throw new NotSupportedException();
    public async Task<T> WithPartiesAsync<T>(string subject, Guid motorcycleId, Func<Driver?, Motorcycle?, Task<T>> work) =>
        await work(await drivers.GetBySubjectAsync(subject), await motorcycles.GetByIdAsync(motorcycleId));
}

internal sealed class FakeMotorcycleEvents : FakeRepository<MotorcycleEvent>, IMotorcycleEventRepository
{
    public Task<bool> ExistsBySourceEventIdAsync(Guid sourceEventId) => Task.FromResult(Items.Any(e => e.SourceEventId == sourceEventId));
    public Task<(IReadOnlyList<MotorcycleEvent> Items, int Total)> GetPageNewestFirstAsync(int page, int pageSize)
    {
        var newestFirst = Items.OrderByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id).ToList();
        IReadOnlyList<MotorcycleEvent> pageItems = newestFirst.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult((pageItems, newestFirst.Count));
    }
}

internal sealed class FakeOutbox : FakeRepository<OutboxMessage>, IOutboxRepository
{
    /// <summary>Set to make the outbox unreachable, as when the database does not answer.</summary>
    public Queue<Exception> NextReadsFailWith { get; } = new();

    /// <summary>The line is the order of the list.</summary>
    public Task<OutboxLine> ReadLineAsync(CancellationToken cancellationToken = default)
    {
        var waiting = Items.Where(m => m.SentAt is null).ToList();
        return Task.FromResult(waiting is [var first, ..]
            ? new OutboxLine(waiting.Count, first.OccurredAt, first.Attempts)
            : OutboxLine.Empty);
    }

    /// <summary>Set to make the next removals fail.</summary>
    public Queue<Exception> NextRemovalsFailWith { get; } = new();

    /// <summary>Called at each removal, after it, with how many went.</summary>
    public Action<int> OnRemoval { get; set; } = _ => { };

    public Task<int> RemoveSentAsync(DateTime sentUntil, int max, CancellationToken cancellationToken = default)
    {
        if (NextRemovalsFailWith.TryDequeue(out var failure))
        {
            OnRemoval(0);
            return Task.FromException<int>(failure);
        }

        var gone = Items.Where(m => m.SentAt <= sentUntil).OrderBy(m => m.SentAt).Take(max).ToList();
        foreach (var message in gone) Items.Remove(message);
        OnRemoval(gone.Count);
        return Task.FromResult(gone.Count);
    }

    public async Task<bool> WithPendingAsync(int max, Func<IReadOnlyList<OutboxMessage>, Task> work)
    {
        if (NextReadsFailWith.TryDequeue(out var failure)) throw failure;
        await work(Items.Where(m => m.SentAt is null).Take(max).ToList());
        return true;
    }
}

/// <summary>
/// The charges, with each claim and record noted as it was asked for. What they do to the rows is SQL, and is tested
/// on the real database (PaymentClaimTests).
/// </summary>
internal sealed class FakePayments : FakeRepository<Payment>, IPaymentRepository
{
    /// <summary>What each of the next claims takes; after them, nothing is due.</summary>
    public Queue<ClaimedCharge[]> Due { get; } = new();

    /// <summary>Set to make the next claims fail, as when the database does not answer.</summary>
    public Queue<Exception> NextClaimsFailWith { get; } = new();

    /// <summary>Set to make the record of the charge of this rental fail.</summary>
    public Guid RecordFailsFor { get; set; }

    public List<(DateTime Now, DateTime ClaimedUntil, int Max)> Claims { get; } = [];
    public List<(string What, Guid RentalId, string? Error, DateTime? At, DateTime? NextAttemptAt)> Recorded { get; } = [];

    public Task<IReadOnlyList<ClaimedCharge>> ClaimDueAsync(DateTime now, DateTime claimedUntil, int max, CancellationToken cancellationToken = default)
    {
        if (NextClaimsFailWith.TryDequeue(out var failure)) throw failure;
        Claims.Add((now, claimedUntil, max));
        return Task.FromResult<IReadOnlyList<ClaimedCharge>>(Due.TryDequeue(out var due) ? due : []);
    }

    public Task RecordAcceptedAsync(ClaimedCharge claim, DateTime acceptedAt, DateTime nextAttemptAt) =>
        RecordAsync(("accepted", claim.RentalId, null, acceptedAt, nextAttemptAt));

    public Task RecordRefusedAsync(ClaimedCharge claim, string reason) =>
        RecordAsync(("refused", claim.RentalId, reason, null, null));

    public Task RecordFailedAsync(ClaimedCharge claim, string reason, DateTime nextAttemptAt) =>
        RecordAsync(("failed", claim.RentalId, reason, null, nextAttemptAt));

    /// <summary>What the next confirmations are answered.</summary>
    public PaymentConfirmation Confirmation { get; set; } = new(ConfirmationOutcome.PaidNow);

    public List<(Guid RentalId, long AmountInCents, string EventId, DateTime ConfirmedAt)> Confirmed { get; } = [];

    public Task<PaymentConfirmation> ConfirmAsync(Guid rentalId, long amountInCents, string eventId, DateTime confirmedAt)
    {
        Confirmed.Add((rentalId, amountInCents, eventId, confirmedAt));
        return Task.FromResult(Confirmation);
    }

    public PaymentLine Line { get; set; } = new(0, null, 0, 0, 0, null);

    public Task<PaymentLine> ReadLineAsync(CancellationToken cancellationToken = default) => Task.FromResult(Line);

    private Task RecordAsync((string, Guid RentalId, string?, DateTime?, DateTime?) record)
    {
        if (record.RentalId == RecordFailsFor) return Task.FromException(new TimeoutException("The database did not answer"));
        lock (Recorded) Recorded.Add(record);
        return Task.CompletedTask;
    }
}

/// <summary>The table of changes, with a clock of its own. What a reading and a removal ask of the rows is SQL, and is tested on the real database.</summary>
internal sealed class FakeLiveChanges : FakeRepository<LiveChange>, ILiveChangeRepository
{
    /// <summary>The time of the database.</summary>
    public DateTime Now { get; set; } = new(2030, 6, 10, 12, 0, 0, DateTimeKind.Utc);

    /// <summary>Since when each reading asked, the ones that failed included.</summary>
    public List<DateTime> ReadSince { get; } = [];

    /// <summary>Set to make a reading fail, or never end.</summary>
    public Func<CancellationToken, Task> BeforeAReading { get; set; } = _ => Task.CompletedTask;

    public async Task<LiveChangeReading> ReadAsync(DateTime? lastReadAt, TimeSpan lookBack, TimeSpan limit, CancellationToken cancellationToken = default)
    {
        var since = (lastReadAt ?? Now) - lookBack;
        ReadSince.Add(since);
        await BeforeAReading(cancellationToken);
        return new LiveChangeReading(Now, [.. Items.Where(c => c.CreatedAt >= since).OrderBy(c => c.CreatedAt)]);
    }

    /// <summary>When each removal was asked, and of what age.</summary>
    public List<(DateTime At, TimeSpan Age, int Max)> Removals { get; } = [];

    /// <summary>What a removal answers: how many went.</summary>
    public Func<int, CancellationToken, Task<int>> Removal { get; set; } = (_, _) => Task.FromResult(0);

    public Task<int> RemoveOlderAsync(TimeSpan age, int max, TimeSpan limit, CancellationToken cancellationToken = default)
    {
        Removals.Add((Now, age, max));
        return Removal(max, cancellationToken);
    }
}

internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public FakeMotorcycles Motorcycles { get; } = new();
    public FakeDrivers Drivers { get; } = new();
    public FakeRentals Rentals { get; }
    public FakeMotorcycleEvents MotorcycleEvents { get; } = new();
    public FakeOutbox Outbox { get; } = new();
    public FakePayments Payments { get; } = new();
    public FakeLiveChanges LiveChanges { get; } = new();

    public FakeUnitOfWork() => Rentals = new FakeRentals(Drivers, Motorcycles);

    /// <summary>Set to make the next commit fail, as the database does when it refuses a row.</summary>
    public Exception? NextCommitFailsWith { get; set; }
    /// <summary>What another request does just before the next commit.</summary>
    public Action BeforeTheCommit { get; set; } = () => { };
    public int Commits { get; private set; }

    IMotorcycleRepository IUnitOfWork.Motorcycles => Motorcycles;
    IDriverRepository IUnitOfWork.Drivers => Drivers;
    IRentalRepository IUnitOfWork.Rentals => Rentals;
    IMotorcycleEventRepository IUnitOfWork.MotorcycleEvents => MotorcycleEvents;
    IOutboxRepository IUnitOfWork.Outbox => Outbox;
    IPaymentRepository IUnitOfWork.Payments => Payments;
    ILiveChangeRepository IUnitOfWork.LiveChanges => LiveChanges;

    public Task<int> CommitAsync()
    {
        BeforeTheCommit();
        if (NextCommitFailsWith is { } failure) { NextCommitFailsWith = null; throw failure; }
        Commits++;
        foreach (var repository in Repositories) repository.Committed();
        return Task.FromResult(1);
    }
    public void DiscardChanges()
    {
        foreach (var repository in Repositories) repository.Discard();
    }
    private IEnumerable<IFakeChangeTracking> Repositories => [Motorcycles, Drivers, Rentals, MotorcycleEvents, Outbox, Payments, LiveChanges];
    public void Dispose() { }
}

/// <summary>A database that fails: the given exception leaves the first repository asked, and the commit.</summary>
internal sealed class FailingUnitOfWork(Exception failure) : IUnitOfWork
{
    public IMotorcycleRepository Motorcycles => throw failure;
    public IDriverRepository Drivers => throw failure;
    public IRentalRepository Rentals => throw failure;
    public IMotorcycleEventRepository MotorcycleEvents => throw failure;
    public IOutboxRepository Outbox => throw failure;
    public IPaymentRepository Payments => throw failure;
    public ILiveChangeRepository LiveChanges => throw failure;
    public Task<int> CommitAsync() => throw failure;
    public void DiscardChanges() { }
    public void Dispose() { }
}

internal sealed class RunOnce : IRetryService
{
    public Task ExecuteAsync(Func<Task> operation) => operation();
    public Task<T> ExecuteAsync<T>(Func<Task<T>> operation) => operation();
}

internal sealed class NoStorage : IStorageService
{
    public Task<string> UploadFileAsync(Stream fileStream, string fileName, string contentType) => throw new NotSupportedException();
    public Task<IReadOnlyList<string>> ListAsync(string folder) => throw new NotSupportedException();
    public Task<byte[]?> ReadAsync(string fileName) => throw new NotSupportedException();
    public Task TryRemoveAsync(IEnumerable<string> fileNames) => throw new NotSupportedException();
}

/// <summary>A storage in memory that records what it was asked to write.</summary>
internal sealed class RecordingStorage : IStorageService
{
    public List<(string Name, string ContentType, byte[] Content)> Stored { get; } = [];
    public IEnumerable<string> Uploaded => Stored.Select(photo => photo.Name);

    public Task<string> UploadFileAsync(Stream fileStream, string fileName, string contentType)
    {
        using var content = new MemoryStream();
        fileStream.CopyTo(content);
        Stored.Add((fileName, contentType, content.ToArray()));
        return Task.FromResult(fileName);
    }

    public Task<IReadOnlyList<string>> ListAsync(string folder) =>
        Task.FromResult<IReadOnlyList<string>>([.. Uploaded.Where(name => name.StartsWith($"{folder}/", StringComparison.Ordinal))]);

    /// <summary>What another request does just before the content is looked for.</summary>
    public Action BeforeARead { get; set; } = () => { };

    public Task<byte[]?> ReadAsync(string fileName)
    {
        BeforeARead();
        return Task.FromResult(Stored.Where(photo => photo.Name == fileName).Select(photo => photo.Content).SingleOrDefault());
    }

    public Task TryRemoveAsync(IEnumerable<string> fileNames)
    {
        foreach (var name in fileNames.ToList()) Stored.RemoveAll(photo => photo.Name == name);
        return Task.CompletedTask;
    }
}
