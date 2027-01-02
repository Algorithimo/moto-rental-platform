using MotorcycleRental.Domain.Events;

namespace MotorcycleRental.Application.LiveUpdates
{
    /// <summary>The open screens of this instance.</summary>
    public interface ILiveChannel
    {
        /// <summary>
        /// Tells a change to whom it concerns: a payment to its driver alone, a motorcycle to every driver, a notification to
        /// every administrator. It ends when each of them took it, and one that stopped reading makes it late.
        /// </summary>
        Task TellAsync(LiveChange change);
    }
}
