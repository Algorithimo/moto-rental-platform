using MotorcycleRental.Api.Errors;
using MotorcycleRental.Application.Payments;

namespace MotorcycleRental.Api.Webhooks
{
    /// <summary>
    /// Where the payment provider tells that a rental was paid (ADR 0012). It is no action of a controller: the signature is
    /// checked over the bytes as they came, before anything reads them as a request.
    /// </summary>
    public static class PaymentWebhookEndpoint
    {
        public const string Path = "/api/webhooks/payments";

        public static async Task AnswerAsync(HttpContext context, PaymentEventReceiver receiver)
        {
            using var body = new MemoryStream();
            await context.Request.Body.CopyToAsync(body, context.RequestAborted);

            var headers = context.Request.Headers;
            if (await receiver.ReceiveAsync(
                headers["webhook-id"].ToString(), headers["webhook-timestamp"].ToString(), headers["webhook-signature"].ToString(), body.ToArray()))
            {
                context.Response.StatusCode = StatusCodes.Status204NoContent;
                return;
            }

            // One sentence for both, so that a stranger does not learn which was wrong; the log says it
            await ErrorAnswer.Of(StatusCodes.Status400BadRequest, "The event was refused: its signature or its time is not valid").WriteAsync(context);
        }
    }
}
