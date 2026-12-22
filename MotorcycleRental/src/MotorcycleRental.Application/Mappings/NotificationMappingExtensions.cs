using System.Text.Json;
using MotorcycleRental.Application.DTOs.Notification;
using MotorcycleRental.Domain.Events;

namespace MotorcycleRental.Application.Mappings
{
    public static class NotificationMappingExtensions
    {
        public static NotificationResponse ToResponse(this MotorcycleEvent notification)
        {
            var kept = ReadKeptEvent(notification.EventData);

            return new NotificationResponse(
                notification.Id,
                notification.MotorcycleId,
                notification.Year,
                notification.CreatedAt,
                kept?.Identifier,
                kept?.Model,
                kept?.Plate
            );
        }

        /// <summary>The event the handler kept as text; null when that text is not an event.</summary>
        private static MotorcycleCreatedEvent? ReadKeptEvent(string? eventData)
        {
            if (string.IsNullOrWhiteSpace(eventData))
            {
                return null;
            }

            try
            {
                return JsonSerializer.Deserialize<MotorcycleCreatedEvent>(eventData);
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
