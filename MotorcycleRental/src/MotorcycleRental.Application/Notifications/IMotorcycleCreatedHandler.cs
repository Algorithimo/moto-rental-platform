using MotorcycleRental.Domain.Events;

namespace MotorcycleRental.Application.Notifications
{
    public enum NotificationOutcome
    {
        Stored,
        NotOfTheCutoffYear,
        AlreadyHandled
    }

    /// <summary>
    /// What the platform does when a motorcycle was registered. Whoever receives the event from a broker calls this;
    /// nothing here knows which broker it is.
    /// </summary>
    public interface IMotorcycleCreatedHandler
    {
        Task<NotificationOutcome> HandleAsync(MotorcycleCreatedEvent motorcycleCreated);
    }
}
