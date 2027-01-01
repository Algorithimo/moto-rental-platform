using System.Diagnostics;
using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.Common;
using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Domain.Interfaces;

namespace MotorcycleRental.Application.Outbox
{
    /// <summary>What one round did. More may be waiting when the batch was full.</summary>
    public sealed record DispatchResult(int Sent, bool Failed, bool MayHaveMore);

    /// <summary>
    /// Sends the events that wait in the outbox, in the order they were stored. It knows no broker: it hands each
    /// event to <see cref="IMessagePublisher"/>.
    /// </summary>
    public class OutboxDispatcher
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMessagePublisher _publisher;
        private readonly OutboxSettings _settings;
        private readonly TimeProvider _clock;
        private readonly ILogger<OutboxDispatcher> _logger;

        public OutboxDispatcher(
            IUnitOfWork unitOfWork,
            IMessagePublisher publisher,
            OutboxSettings settings,
            TimeProvider clock,
            ILogger<OutboxDispatcher> logger)
        {
            _unitOfWork = unitOfWork;
            _publisher = publisher;
            _settings = settings;
            _clock = clock;
            _logger = logger;
        }

        /// <summary>
        /// One round: sends at most a batch, and stops at the first event that fails, so that the order is kept. An
        /// event that was published and could not be marked is published again in a later round; whoever receives it
        /// recognises the id.
        /// </summary>
        public async Task<DispatchResult> DispatchAsync(CancellationToken stopping = default)
        {
            var sent = 0;
            var failed = false;

            await _unitOfWork.Outbox.WithPendingAsync(_settings.BatchSize, async pending =>
            {
                if (pending is [var oldest, ..])
                {
                    // Written before sending, which may take long with a broker that does not answer
                    _logger.LogInformation("Events wait in the outbox; the oldest has waited {OldestAgeSeconds} s and was tried {OldestAttempts} times",
                        (long)OutboxState.AgeOf(oldest.OccurredAt, _clock).TotalSeconds, oldest.Attempts);
                }

                foreach (var message in pending)
                {
                    if (failed || stopping.IsCancellationRequested)
                    {
                        break;
                    }

                    if (await TrySendAsync(message))
                    {
                        sent++;
                    }
                    else
                    {
                        failed = true;
                    }
                }
            });

            return new DispatchResult(sent, failed, MayHaveMore: sent == _settings.BatchSize);
        }

        private async Task<bool> TrySendAsync(OutboxMessage message)
        {
            using var span = EventTrace.Start($"send {message.Type}", ActivityKind.Producer, message.TraceParent);
            span?.SetTag("messaging.operation.type", "send");

            try
            {
                await message.PublishWithAsync(_publisher);
            }
            catch (Exception ex)
            {
                // A failed attempt is not exported: one for each try would fill the trace of the request during an outage
                // (D284). The outbox and the warning below, inside the span and so with its trace, tell it
                span?.ActivityTraceFlags &= ~ActivityTraceFlags.Recorded;
                message.MarkAsFailed($"{ex.GetType().Name}: {LogValue.Clean(ex.Message)}");
                _logger.LogWarning(ex, "Event {EventId} was not sent at attempt {Attempt}; it is tried again, and the events after it wait",
                    message.Id, message.Attempts);
                return false;
            }

            message.MarkAsSent(_clock.GetUtcNow().UtcDateTime);
            return true;
        }
    }
}
