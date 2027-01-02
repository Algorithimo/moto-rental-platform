using Microsoft.AspNetCore.SignalR;
using MotorcycleRental.Api.Security;
using MotorcycleRental.Application.LiveUpdates;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Events;

namespace MotorcycleRental.Api.LiveUpdates
{
    /// <summary>
    /// The names and the bodies of the messages, which are a contract with the front end. Each is a hint that carries ids and a
    /// state: the page reads the rest from the API (ADR 0012).
    /// </summary>
    public sealed class LiveChannel(IHubContext<DriverHub> drivers, IHubContext<AdministratorHub> administrators) : ILiveChannel
    {
        public Task TellAsync(LiveChange change) => change.Kind switch
        {
            LiveChangeKind.Payment => drivers.Clients.User(change.Subject!)
                .SendAsync("paymentChanged", new { RentalId = change.RecordId, Status = change.PaymentStatus.ToString() }),
            LiveChangeKind.Availability => drivers.Clients.All
                .SendAsync("availabilityChanged", new { MotorcycleId = change.RecordId, change.Available }),
            LiveChangeKind.Notification => administrators.Clients.All
                .SendAsync("notificationAdded", new { NotificationId = change.RecordId }),
            _ => throw new ArgumentOutOfRangeException(nameof(change), change.Kind, "No message for this kind of change")
        };
    }

    /// <summary>The person of a connection is the "sub" of the token, as in the rest of the API.</summary>
    public sealed class PersonOfTheToken : IUserIdProvider
    {
        public string? GetUserId(HubConnectionContext connection) => connection.User.Subject();
    }
}
