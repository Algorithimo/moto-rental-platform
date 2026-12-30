namespace MotorcycleRental.Domain.Enums
{
    /// <summary>Waiting from the return on; Paid by a signed event of the provider, and then for good; Refused when the provider refused the charge (ADR 0012).</summary>
    public enum PaymentStatus
    {
        Waiting,
        Paid,
        Refused
    }
}
