using System.Security.Cryptography;
using System.Text;
using MotorcycleRental.Api.Errors;
using MotorcycleRental.Api.Security;
using MotorcycleRental.Application.ExternalServices;

namespace MotorcycleRental.Api.Idempotency
{
    /// <summary>
    /// Applies a request once for each Idempotency-Key, on the endpoints marked with <see cref="IdempotentAttribute"/>:
    /// claims the key, runs the endpoint, keeps its answer and only then sends it. A repeated request gets the answer
    /// that was kept (ADR 0009). Without the header, or on another endpoint, it does nothing.
    /// </summary>
    public class IdempotencyMiddleware(
        RequestDelegate next,
        IdempotencySettings settings,
        TimeProvider clock,
        ILogger<IdempotencyMiddleware> logger)
    {
        public const string ReplayedHeader = "Idempotency-Replayed";

        /// <summary>An operation takes milliseconds: a client that waits this long finds the answer.</summary>
        private const string SecondsToWait = "1";

        // A request adds one key and removes up to this many, so what accumulated goes down with use
        private const int RemovalRound = 100;

        private static readonly TimeSpan RemovalLimit = TimeSpan.FromSeconds(5);

        public async Task InvokeAsync(HttpContext context, IIdempotencyStore store)
        {
            var marked = context.GetEndpoint()?.Metadata.GetMetadata<IdempotentAttribute>() is not null;
            if (!marked || !context.Request.Headers.TryGetValue(IdempotencyKey.Header, out var key))
            {
                await next(context);
                return;
            }

            if (!IdempotencyKey.IsValid(key))
            {
                await ErrorAnswer.Of(StatusCodes.Status400BadRequest,
                    $"The header {IdempotencyKey.Header} must have one value of 1 to {IdempotencyKey.MaxLength} characters, with no control character")
                    .WriteAsync(context);
                return;
            }

            var requestHash = await HashOfTheBodyAsync(context.Request);
            var now = clock.GetUtcNow().UtcDateTime;
            var claim = new IdempotencyClaim(Guid.NewGuid(), ScopeOf(context), key.ToString(), requestHash, now, now + settings.ClaimTime);

            switch (await store.ClaimAsync(claim))
            {
                case null:
                    // After the answer was delivered, so that no client waits. The store is still alive there, because
                    // the parameters of this method already read the services of the request.
                    context.Response.OnCompleted(() => RemoveExpiredAsync(store, claim.ClaimedAt - settings.RemoveAfter));
                    await RunAsync(context, store, claim);
                    break;
                case var holder when holder.RequestHash != requestHash:
                    await ErrorAnswer.Of(StatusCodes.Status422UnprocessableEntity,
                        $"This {IdempotencyKey.Header} was already used with another request. Use a new key for a new request")
                        .WriteAsync(context);
                    break;
                case { Answer: { } answer }:
                    context.Response.Headers[ReplayedHeader] = "true";
                    await SendAsync(context.Response, answer);
                    break;
                default:
                    context.Response.Headers.RetryAfter = SecondsToWait;
                    await ErrorAnswer.Of(StatusCodes.Status409Conflict,
                        $"The first request with this {IdempotencyKey.Header} is still running. Try again in a moment")
                        .WriteAsync(context);
                    break;
            }
        }

        /// <summary>Catches everything: the next request with a new key tries again.</summary>
        private async Task RemoveExpiredAsync(IIdempotencyStore store, DateTime expiredUntil)
        {
            try
            {
                // not the token of the request: the answer is already with the client
                using var limit = new CancellationTokenSource(RemovalLimit);
                await store.RemoveExpiredAsync(expiredUntil, RemovalRound, limit.Token);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "The expired idempotency keys could not be removed; a later request tries again");
            }
        }

        /// <summary>The first request: its answer is kept before it is sent, unless the system failed.</summary>
        private async Task RunAsync(HttpContext context, IIdempotencyStore store, IdempotencyClaim claim)
        {
            StoredAnswer answer;
            try
            {
                answer = await AnswerOfTheEndpointAsync(context);
            }
            catch
            {
                await TryAsync(() => store.ReleaseAsync(claim.Id), claim);
                throw;
            }

            await TryAsync(() => answer.Status >= StatusCodes.Status500InternalServerError
                ? store.ReleaseAsync(claim.Id)
                : KeepAsync(store, claim, answer), claim);

            await SendAsync(context.Response, answer);
        }

        private async Task KeepAsync(IIdempotencyStore store, IdempotencyClaim claim, StoredAnswer answer)
        {
            if (!await store.CompleteAsync(claim.Id, answer, claim.ClaimedAt + settings.KeyLifetime))
            {
                logger.LogWarning("The operation of claim {ClaimId} ended after the claim expired and another request took the key or it was removed", claim.Id);
            }
        }

        /// <summary>
        /// The whole answer, written to memory. The endpoint is not told that the client left: the framework stops
        /// writing an answer that nobody reads, and this one is read by the next request.
        /// </summary>
        private async Task<StoredAnswer> AnswerOfTheEndpointAsync(HttpContext context)
        {
            var response = context.Response;
            var client = (response.Body, Left: context.RequestAborted);
            using var written = new MemoryStream();
            response.Body = written;
            context.RequestAborted = CancellationToken.None;
            try
            {
                await next(context);

                // a status that the framework chose has no body yet, and would get another one at each repetition
                if (response.StatusCode >= StatusCodes.Status400BadRequest && written.Length == 0)
                {
                    await ErrorAnswer.From(response.StatusCode).WriteAsync(context);
                }
            }
            finally
            {
                response.Body = client.Body;
                context.RequestAborted = client.Left;
            }

            return new StoredAnswer(response.StatusCode, response.ContentType, response.Headers.Location, written.ToArray());
        }

        private static async Task SendAsync(HttpResponse response, StoredAnswer answer)
        {
            response.StatusCode = answer.Status;
            response.ContentType = answer.ContentType;
            if (answer.Location is not null) response.Headers.Location = answer.Location;
            await response.Body.WriteAsync(answer.Body);
        }

        /// <summary>
        /// The operation has ended, and what happens to its key does not change what the client is told. A key left
        /// claimed is free again when the claim expires.
        /// </summary>
        private async Task TryAsync(Func<Task> work, IdempotencyClaim claim)
        {
            try
            {
                await work();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "The key of claim {ClaimId} could not be updated; it stays claimed until {ExpiresAt}", claim.Id, claim.ExpiresAt);
            }
        }

        /// <summary>
        /// Where a key counts: the person, the method and the address. As a hash it has one size whatever the address. The
        /// person comes first, because the address is written by the client.
        /// </summary>
        private static string ScopeOf(HttpContext context) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
                $"{context.User.Subject()}\n{context.Request.Method} {context.Request.Path.ToString().TrimEnd('/').ToLowerInvariant()}")));

        private static async Task<string> HashOfTheBodyAsync(HttpRequest request)
        {
            // the limit of size was already applied, so the body is small
            request.EnableBuffering();
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(request.Body, request.HttpContext.RequestAborted));
            request.Body.Position = 0;
            return hash;
        }
    }
}
