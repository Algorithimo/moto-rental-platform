using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.Api.LiveUpdates;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>
/// An open page: a WebSocket with the JSON protocol of SignalR and the token in the address, as a browser opens it. The
/// package of the client of SignalR sends the token in a header, which a browser cannot.
/// </summary>
public sealed class LiveScreen : IAsyncDisposable
{
    public const string Driver = "/api/live/driver", Administrator = "/api/live/administrator";

    private const char EndOfMessage = '\u001e';

    private readonly ClientWebSocket _socket = new();
    private readonly CancellationTokenSource _leaves = new();
    private readonly ConcurrentQueue<string> _told = [];
    private Task _reading = Task.CompletedTask;

    /// <summary>What it was told, in order: the name of the message and its body.</summary>
    public IReadOnlyList<string> Told => [.. _told];

    /// <summary>Ends when the server closed the connection, or cut it.</summary>
    public Task Ended => _reading;

    /// <summary>
    /// Opens it and waits for the server to have it registered, or a change stored at once could be told before that. With
    /// <paramref name="reads"/> off it stays open and never reads again.
    /// </summary>
    public static async Task<LiveScreen> OpenAsync(WebApplicationFactory<Program> host, string address, string? token, string? origin = null, bool reads = true)
    {
        using var client = host.CreateClient();
        var connections = host.Services.GetRequiredService<LiveConnections>();
        var before = connections.Count;
        var screen = new LiveScreen();
        if (origin is not null) screen._socket.Options.SetRequestHeader("Origin", origin);
        if (!reads) screen._socket.Options.SetBuffer(receiveBufferSize: 256, sendBufferSize: 256);

        var url = new UriBuilder(client.BaseAddress!) { Scheme = "ws", Path = address, Query = token is null ? "" : $"access_token={token}" };
        await screen._socket.ConnectAsync(url.Uri, TestContext.Current.CancellationToken);
        await screen._socket.SendAsync(Encoding.UTF8.GetBytes("{\"protocol\":\"json\",\"version\":1}" + EndOfMessage),
            WebSocketMessageType.Text, endOfMessage: true, TestContext.Current.CancellationToken);
        Assert.Equal("{}", await screen.NextAsync(new StringBuilder(), TestContext.Current.CancellationToken));
        await Eventually.TrueAsync(() => Task.FromResult(connections.Count > before), "the server registers the connection");

        if (reads) screen._reading = screen.ReadAsync();
        return screen;
    }

    public Task UntilToldAsync(string message) =>
        Eventually.TrueAsync(() => Task.FromResult(_told.Contains(message)), $"told {message}", seen: () => $"Told: {string.Join(" | ", _told)}");

    private async Task ReadAsync()
    {
        var left = new StringBuilder();
        try
        {
            while (await NextAsync(left, _leaves.Token) is { } text)
            {
                var message = JsonDocument.Parse(text).RootElement;
                // 1 is an invocation; the others are the pings and the notice of the end
                if (message.GetProperty("type").GetInt32() == 1)
                    _told.Enqueue($"{message.GetProperty("target").GetString()} {Assert.Single(message.GetProperty("arguments").EnumerateArray()).GetRawText()}");
            }
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException)
        {
            // cut, and not closed
        }
    }

    /// <summary>The next message; null when the server closed.</summary>
    private async Task<string?> NextAsync(StringBuilder left, CancellationToken cancellationToken)
    {
        var buffer = new byte[4096];
        while (true)
        {
            var text = left.ToString();
            if (text.IndexOf(EndOfMessage) is >= 0 and var end)
            {
                left.Remove(0, end + 1);
                return text[..end];
            }

            var received = await _socket.ReceiveAsync(buffer.AsMemory(), cancellationToken);
            if (received.MessageType == WebSocketMessageType.Close) return null;
            left.Append(Encoding.UTF8.GetString(buffer, 0, received.Count));
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _leaves.CancelAsync();
        await _reading;
        _socket.Dispose();
        _leaves.Dispose();
    }
}
