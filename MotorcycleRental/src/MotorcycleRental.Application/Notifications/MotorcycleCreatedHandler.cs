using System.Text.Json;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.Domain.Interfaces;

namespace MotorcycleRental.Application.Notifications
{
    public class MotorcycleCreatedHandler : IMotorcycleCreatedHandler
    {
        /// <summary>The refusal of the database when two deliveries of one event are stored at the same moment.</summary>
        public const string AlreadyHandledCode = "EVENT_ALREADY_HANDLED";

        private readonly IUnitOfWork _unitOfWork;
        private readonly MotorcycleNotificationSettings _settings;

        public MotorcycleCreatedHandler(IUnitOfWork unitOfWork, MotorcycleNotificationSettings settings)
        {
            _unitOfWork = unitOfWork;
            _settings = settings;
        }

        public async Task<NotificationOutcome> HandleAsync(MotorcycleCreatedEvent motorcycleCreated)
        {
            if (motorcycleCreated.Year != _settings.CutoffYear)
            {
                return NotificationOutcome.NotOfTheCutoffYear;
            }

            // A broker may deliver the same event more than once
            if (await _unitOfWork.MotorcycleEvents.ExistsBySourceEventIdAsync(motorcycleCreated.Id))
            {
                return NotificationOutcome.AlreadyHandled;
            }

            var notification = new MotorcycleEvent(
                motorcycleCreated.MotorcycleId,
                EventType.MotorcycleCreated,
                motorcycleCreated.Year,
                JsonSerializer.Serialize(motorcycleCreated),
                motorcycleCreated.Id
            );
            notification.MarkAsProcessed();

            await _unitOfWork.MotorcycleEvents.AddAsync(notification); // a trigger tells the open screens (D304)

            try
            {
                await _unitOfWork.CommitAsync();
            }
            catch (BusinessRuleException ex) when (ex.Code == AlreadyHandledCode)
            {
                // Two deliveries passed the check above at the same moment; the unique index let one through
                return NotificationOutcome.AlreadyHandled;
            }

            return NotificationOutcome.Stored;
        }
    }
}
