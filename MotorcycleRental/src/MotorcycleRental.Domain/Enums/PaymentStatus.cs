namespace MotorcycleRental.Domain.Enums
{
    /// <summary>Waiting from the return on; Refused when the provider refused the charge for good (ADR 0012).</summary>
    public enum PaymentStatus
    {
        Waiting,
        Refused
    }
}
