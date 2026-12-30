using MotorcycleRental.Domain.Entities;

namespace MotorcycleRental.Application.Common
{
    /// <summary>Who asks for something: the id of the person in the identity provider, and whether it is an administrator.</summary>
    public sealed record Caller(string Subject, bool IsAdministrator)
    {
        // A comparison with null becomes IS NULL in the database, and finds the drivers stored with no person
        public string Subject { get; } = !string.IsNullOrWhiteSpace(Subject)
            ? Subject
            : throw new ArgumentException("A caller is a person: the subject cannot be empty", nameof(Subject));

        /// <summary>
        /// Who may read a driver, their photo and their rentals: the administrator, and the driver themself. To change them,
        /// only <see cref="Driver.BelongsTo"/> counts, whatever other role the caller has (D210).
        /// </summary>
        public bool MayRead(Driver driver) => IsAdministrator || driver.BelongsTo(Subject);
    }
}
