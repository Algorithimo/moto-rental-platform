namespace MotorcycleRental.Infrastructure.Data
{
    /// <summary>
    /// Where the password of a new connection comes from when the database is signed in with a managed identity
    /// (setting "Database:Authentication"). The value is a secret: it is never written to a log.
    /// </summary>
    public interface IDatabaseTokenProvider
    {
        ValueTask<string> GetTokenAsync(CancellationToken cancellationToken);
    }
}
