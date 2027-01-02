namespace MotorcycleRental.Domain.Events
{
    /// <summary>The changes of one reading and when it was made, by the clock of the database, also when there is none.</summary>
    public sealed record LiveChangeReading(DateTime ReadAt, IReadOnlyList<LiveChange> Changes);
}
