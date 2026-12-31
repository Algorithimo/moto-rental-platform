using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>
/// The events of the payment provider, signed as ADR 0012 says and not with the code of the product. A test changes the
/// headers of the request to spoil it.
/// </summary>
public static class SignedEvents
{
    public const string Address = "/api/webhooks/payments";

    /// <summary>The time of the host of the suite, which does not pass.</summary>
    public static readonly long Now = new DateTimeOffset(ApiFixture.Today.AddHours(12), TimeSpan.Zero).ToUnixTimeSeconds();

    public static string NewSecret() => "whsec_" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public static string Paid(Guid rental, long amountInCents = 21000, string currency = "BRL") =>
        $$$"""{"type":"payment.confirmed","timestamp":"2030-06-10T12:00:00Z","data":{"rentalId":"{{{rental}}}","amountInCents":{{{amountInCents}}},"currency":"{{{currency}}}","simulated":true}}""";

    public static string Sign(string secret, string id, string time, string body) => "v1," + Convert.ToBase64String(
        HMACSHA256.HashData(Convert.FromBase64String(secret["whsec_".Length..]), Encoding.UTF8.GetBytes($"{id}.{time}.{body}")));

    /// <summary>The event as an honest provider sends it. The time is the one of the suite when none is given.</summary>
    public static HttpRequestMessage EventRequest(this ApiFixture api, string body, string id = "evt_a", long? time = null)
    {
        var text = $"{time ?? Now}";
        var request = new HttpRequestMessage(HttpMethod.Post, Address) { Content = new ByteArrayContent(Encoding.UTF8.GetBytes(body)) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        request.Headers.Add("webhook-id", id);
        request.Headers.Add("webhook-timestamp", text);
        request.Headers.Add("webhook-signature", Sign(api.WebhookSecret, id, text, body));
        return request;
    }

    /// <summary>Sends it with no token, as the provider does.</summary>
    public static async Task<Answer> SendAsync(this ApiFixture api, HttpRequestMessage request, HttpClient? client = null)
    {
        using var nobody = client is null ? api.NewClient().SignIn(null) : null;
        using (request)
        {
            using var response = await (client ?? nobody!).SendAsync(request, TestContext.Current.CancellationToken);
            if (response.IsSuccessStatusCode) Assert.Empty(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
            return await Answer.FromAsync(response);
        }
    }

    public static Task<Answer> SendEventAsync(this ApiFixture api, string body, string id = "evt_a", long? time = null, HttpClient? client = null) =>
        api.SendAsync(api.EventRequest(body, id, time), client);
}
