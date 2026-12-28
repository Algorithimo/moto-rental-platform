using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>How the database is out for whoever passes through the door.</summary>
public enum Outage
{
    /// <summary>The connections it has are dropped, and each new one too.</summary>
    Closed,

    /// <summary>Connections are accepted and nothing is ever answered.</summary>
    Silent
}

/// <summary>
/// Stands between one host and the database, on a port of its own, so that the database can be out for that host alone:
/// the other hosts and the assertions go straight to it.
/// </summary>
internal sealed class DatabaseDoor : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly ConcurrentDictionary<TcpClient, bool> _clients = new();
    private readonly string _host;
    private readonly int _port;
    private volatile object? _outage;

    public DatabaseDoor(string host, int port)
    {
        (_host, _port) = (host, port);
        _listener.Start();
        _ = AcceptAsync();
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public void Shut(Outage outage)
    {
        _outage = outage;
        if (outage == Outage.Closed) DropAll();
    }

    /// <summary>What was sent during a silence is lost, so the connections of that time are dropped.</summary>
    public void Open()
    {
        _outage = null;
        DropAll();
    }

    private void DropAll()
    {
        foreach (var client in _clients.Keys) client.Dispose();
    }

    private async Task AcceptAsync()
    {
        try
        {
            while (true) _ = ServeAsync(await _listener.AcceptTcpClientAsync());
        }
        catch (Exception ex) when (ex is SocketException or ObjectDisposedException)
        {
            // the door was removed
        }
    }

    private async Task ServeAsync(TcpClient client)
    {
        using var server = new TcpClient();
        try
        {
            _clients[client] = true;
            if (_outage is Outage.Closed) return;

            await server.ConnectAsync(_host, _port);
            await Task.WhenAny(ForwardAsync(client, server), ForwardAsync(server, client));
        }
        catch (Exception ex) when (ex is SocketException or ObjectDisposedException)
        {
            // dropped while it was connecting
        }
        finally
        {
            _clients.TryRemove(client, out _);
            client.Dispose();
        }
    }

    private async Task ForwardAsync(TcpClient from, TcpClient to)
    {
        try
        {
            var (source, target) = (from.GetStream(), to.GetStream());
            var buffer = new byte[8192];
            for (int read; (read = await source.ReadAsync(buffer)) > 0;)
            {
                if (_outage is not Outage.Silent) await target.WriteAsync(buffer.AsMemory(0, read));
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // one of the two sides closed the connection
        }
    }

    public void Dispose()
    {
        _listener.Dispose();
        DropAll();
    }
}
