namespace MotorcycleRental.Domain.Enums
{
    /// <summary>What the open screens are told of.</summary>
    public enum LiveChangeKind
    {
        /// <summary>A payment was paid or refused.</summary>
        Payment,

        /// <summary>A motorcycle was rented or returned.</summary>
        Availability,

        /// <summary>A notification was stored.</summary>
        Notification
    }
}
