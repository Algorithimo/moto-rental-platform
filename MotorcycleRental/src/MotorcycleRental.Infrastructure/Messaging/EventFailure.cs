using MotorcycleRental.Application.Common;
using MotorcycleRental.Infrastructure.Services;

namespace MotorcycleRental.Infrastructure.Messaging
{
    public enum AfterFailure
    {
        /// <summary>Give the event back to the queue after a wait, with no limit of attempts.</summary>
        KeepInTheQueue,
        TryAgain,

        /// <summary>Move the event to the dead-letter queue.</summary>
        SetAside
    }

    /// <summary>
    /// What a consumer does with an event that it could not handle. A failure that can pass says nothing against the
    /// event, so the event waits for it to pass; any other failure is taken as one of the event itself.
    /// </summary>
    public static class EventFailure
    {
        public const int MaxAttempts = 3;

        private static readonly TimeSpan FirstWait = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(60);

        public static AfterFailure Decide(Exception error, int attempt)
        {
            if (TransientFailures.IsTransient(error))
            {
                return AfterFailure.KeepInTheQueue;
            }

            return attempt < MaxAttempts ? AfterFailure.TryAgain : AfterFailure.SetAside;
        }

        public static TimeSpan WaitAfter(int failures) => GrowingWait.After(failures, FirstWait, LongestWait);
    }
}
