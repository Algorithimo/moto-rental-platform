namespace MotorcycleRental.Domain.Enums
{
    /// <summary>Active from its creation until the motorcycle is returned; Completed after that. No operation leads to Cancelled.</summary>
    public enum RentalStatus
    {
        Active,
        Completed,
        Cancelled
    }
}
