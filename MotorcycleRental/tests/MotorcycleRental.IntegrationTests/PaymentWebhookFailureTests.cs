using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>What the provider receives, and what is stored, when something fails (S15 to S25 of the plan of #68).</summary>
[Collection(ApiCollection.Name)]
public class PaymentWebhookFailureTests(ApiFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    private async Task<Guid> WaitingAsync() => Assert.Single(await api.StoreChargesAsync(DateTime.UtcNow));

    /// <summary>An event with the time of now, for a host with the clock of the system.</summary>
    private Task<Answer> SendAsync(HttpClient client, Guid rental, string id = "evt_a") =>
        api.SendEventAsync(SignedEvents.Paid(rental), id, Now, client);

    [Fact]
    public async Task With_no_secret_the_address_does_not_exist()
    {
        var log = new RecordedLog();
        await using var host = api.NewHost(b =>
        {
            b.UseSetting("Payments:Webhook:Secret", "");
            b.ConfigureTestServices(services => services.AddSingleton<ILoggerFactory>(log));
        });
        using var nobody = host.CreateClient().SignIn(null);
        using var signedIn = host.CreateClient();
        var rental = await WaitingAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(nobody, rental)).Status);
        (await SendAsync(signedIn, rental)).AssertNotFound("There is nothing at this address");

        Assert.Equal(PaymentStatus.Waiting, (await api.PaymentOfAsync(rental)).Status);
        Assert.Contains("Payments:Webhook:Secret", Assert.Single(log.Entries, e => e.Level == LogLevel.Warning).Text);
    }
}
