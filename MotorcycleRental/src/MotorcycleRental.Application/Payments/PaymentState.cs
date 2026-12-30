namespace MotorcycleRental.Application.Payments
{
    /// <summary>
    /// How the charges are: how many the provider never accepted, how long the oldest of them has waited and the largest
    /// number of attempts among them; and how many were refused for good, which nobody asks for again.
    /// </summary>
    public sealed record PaymentState(int Waiting, TimeSpan OldestAge, int MostAttempts, int Refused);
}
