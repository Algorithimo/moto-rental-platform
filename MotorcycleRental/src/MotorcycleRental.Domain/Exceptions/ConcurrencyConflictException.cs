namespace MotorcycleRental.Domain.Exceptions
{
    /// <summary>
    /// Someone else changed the same record between the moment it was read and the moment it was saved.
    /// </summary>
    public class ConcurrencyConflictException : DomainException
    {
        public ConcurrencyConflictException(string message) : base(message)
        {
        }
    }
}
