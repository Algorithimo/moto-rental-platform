namespace MotorcycleRental.Application.ExternalServices
{
    /// <summary>Who charges the driver (ADR 0012).</summary>
    public interface IPaymentProvider
    {
        /// <summary>
        /// Asks for the charge of a rental, in Brazilian reais. Asking again for the same rental and amount makes no
        /// second charge. A provider that fails is an answer and not an exception; only the cancellation is one.
        /// </summary>
        Task<ChargeAnswer> AskAsync(Guid rentalId, long amountInCents, CancellationToken cancellationToken);
    }

    public enum ChargeOutcome
    {
        /// <summary>The provider has the charge. It is not a payment: that comes later, by an event.</summary>
        Accepted,

        /// <summary>The provider will never take this charge.</summary>
        RefusedForGood,

        /// <summary>The request itself was refused (a wrong secret, for example): somebody has to correct something here.</summary>
        RequestRefused,

        /// <summary>No answer, or one that says nothing about the charge.</summary>
        Failed
    }

    /// <summary>What the provider answered. The detail is written by us and stored: never what the provider wrote.</summary>
    public sealed record ChargeAnswer(ChargeOutcome Outcome, string Detail);
}
