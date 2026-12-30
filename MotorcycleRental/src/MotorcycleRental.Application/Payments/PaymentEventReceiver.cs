using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.Common;
using MotorcycleRental.Domain.Interfaces;

namespace MotorcycleRental.Application.Payments
{
    /// <summary>
    /// Takes an event of the provider: believes it by its signature and its time, and pays the rental it names. It is safe
    /// to call twice with the same event (ADR 0012).
    /// </summary>
    public class PaymentEventReceiver(WebhookVerifier verifier, IUnitOfWork unitOfWork, TimeProvider clock, ILogger<PaymentEventReceiver> logger)
    {
        private const string Currency = "BRL";
        private const long NoAmountDue = -1;

        /// <summary>
        /// False when the event is not believed. Every other is acknowledged, also one that nothing can be done with:
        /// sending it again would change nothing. What comes from the request goes to the log on one line, and the body never.
        /// </summary>
        public async Task<bool> ReceiveAsync(string id, string timestamp, string signatures, byte[] body)
        {
            var eventId = LogValue.CleanAndCut(id);
            var check = verifier.Check(id, timestamp, signatures, body);
            if (check != WebhookCheck.Good)
            {
                logger.LogWarning("The event {EventId} was refused: its {Wrong} is not valid", eventId, check == WebhookCheck.WrongTime ? "time" : "signature");
                return false;
            }

            var received = PaymentEvent.Read(body);
            if (received is null)
            {
                logger.LogError("The event {EventId} is signed by the provider and cannot be read: nothing was done", eventId);
                return true;
            }

            if (received.Type != PaymentEvent.Confirmed)
            {
                logger.LogInformation("The event {EventId} is of a kind that is not known, {Type}: nothing was done", eventId, LogValue.CleanAndCut(received.Type));
                return true;
            }

            // The same number in another currency is another amount
            var confirmation = await unitOfWork.Payments.ConfirmAsync(received.RentalId,
                received.Currency == Currency ? received.AmountInCents : NoAmountDue, id, clock.GetUtcNow().UtcDateTime);

            switch (confirmation.Outcome)
            {
                case ConfirmationOutcome.PaidNow:
                    logger.LogInformation("The rental {RentalId} was paid, by the event {EventId}", received.RentalId, eventId);
                    break;
                case ConfirmationOutcome.AlreadyPaid:
                    logger.LogInformation("The rental {RentalId} was already paid when the event {EventId} arrived: nothing changed", received.RentalId, eventId);
                    break;
                case ConfirmationOutcome.NoPayment:
                    logger.LogWarning("The event {EventId} says that the rental {RentalId} was paid, and there is no payment for it", eventId, received.RentalId);
                    break;
                default:
                    logger.LogError("The event {EventId} says that the rental {RentalId} was paid with {AmountInCents} {Currency} and the amount due is {AmountDueInCents} BRL, in cents: nothing changed",
                        eventId, received.RentalId, received.AmountInCents, LogValue.CleanAndCut(received.Currency), confirmation.AmountDueInCents);
                    break;
            }

            return true;
        }
    }
}
