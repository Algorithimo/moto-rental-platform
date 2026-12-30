using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using MotorcycleRental.PaymentSimulator;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>
/// The real payment simulator in the process of the test, and a receiver of its events. The secrets are made at each
/// run. It can be stopped and started again at the same address, and then it has forgotten its charges.
/// </summary>
public sealed class RunningSimulator : IAsyncDisposable
{
    private readonly string _ofTheControls = NewSecret();
    private readonly string _ofTheEvents = "whsec_" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    private readonly HttpClient _client = new();
    private readonly ConcurrentQueue<(Guid Rental, long AmountInCents)> _confirmed = [];
    private WebApplication _receiver = null!;
    private Simulator? _simulator;
    private Uri? _address;

    private RunningSimulator() { }

    public string Secret { get; } = NewSecret();

    /// <summary>Where the charges are asked for. It stays the same while the simulator is stopped.</summary>
    public Uri Url => _address!;

    /// <summary>What the events that arrived say was charged.</summary>
    public IReadOnlyCollection<(Guid Rental, long AmountInCents)> Confirmed => _confirmed;

    public static string NewSecret() => $"secret-{Guid.NewGuid():N}";

    public static async Task<RunningSimulator> StartNewAsync()
    {
        var running = new RunningSimulator();
        running._receiver = await RealWebServer.StartAsync(async http =>
        {
            var data = (await JsonDocument.ParseAsync(http.Request.Body)).RootElement.GetProperty("data");
            running._confirmed.Enqueue((data.GetProperty("rentalId").GetGuid(), data.GetProperty("amountInCents").GetInt64()));
        });
        await running.StartAsync();
        return running;
    }

    public async Task StartAsync()
    {
        _simulator = new Simulator(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Webhook:Url"] = _receiver.Urls.Single(),
            ["Webhook:Secret"] = _ofTheEvents,
            ["Webhook:ConfirmAfterSeconds"] = "0",
            ["Charges:Secret"] = Secret,
            ["Controls:Secret"] = _ofTheControls,
            ["Charges:Url"] = _address?.ToString() ?? "http://127.0.0.1:0",
            ["Controls:Url"] = "http://127.0.0.1:0"
        }).Build());
        await _simulator.StartAsync();
        _address = _simulator.ChargesAddress;
    }

    public async Task StopAsync()
    {
        if (_simulator is not null) await _simulator.DisposeAsync();
        _simulator = null;
    }

    public async Task SetModeAsync(string mode)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, new Uri(_simulator!.ControlsAddress, "/mode")) { Content = JsonContent.Create(new { mode }) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _ofTheControls);
        using var answer = await _client.SendAsync(request, TestContext.Current.CancellationToken);
        answer.EnsureSuccessStatusCode();
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        await _receiver.DisposeAsync();
        _client.Dispose();
    }
}
