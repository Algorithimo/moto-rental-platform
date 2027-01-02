using Microsoft.AspNetCore.SignalR;

namespace MotorcycleRental.Api.LiveUpdates
{
    /// <summary>A hub that only speaks: it has no method for a client to call, so none can name a group or a person.</summary>
    public abstract class LiveHub(LiveConnections connections) : Hub
    {
        public override Task OnConnectedAsync()
        {
            connections.Opened();
            return Task.CompletedTask;
        }

        public override Task OnDisconnectedAsync(Exception? exception)
        {
            connections.Closed();
            return Task.CompletedTask;
        }
    }

    /// <summary>Where the screens of the drivers are connected.</summary>
    public sealed class DriverHub(LiveConnections connections) : LiveHub(connections);

    /// <summary>Where the screens of the administrators are connected.</summary>
    public sealed class AdministratorHub(LiveConnections connections) : LiveHub(connections);
}
