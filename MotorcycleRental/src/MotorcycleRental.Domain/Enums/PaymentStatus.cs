namespace MotorcycleRental.Domain.Enums
{
    /// <summary>Waiting from the return on; Paid when the payment provider confirmed it, and then for good; Refused when the provider refused the charge.</summary>
    public enum PaymentStatus
    {
        Waiting,
        Paid,
        Refused
    }
}
