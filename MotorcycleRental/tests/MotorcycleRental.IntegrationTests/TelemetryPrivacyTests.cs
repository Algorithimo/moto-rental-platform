using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using MotorcycleRental.Api.Webhooks;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.IntegrationTests.Support;
using Npgsql;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// What leaves in the traces and the metrics is a list of allowed names (D261). The proof is made over the bytes that
/// left the process, and each test first shows that the work was recorded: an empty body has no personal data either.
/// </summary>
[Collection(ApiCollection.Name)]
public class TelemetryPrivacyTests(ApiFixture api) : IAsyncLifetime
{
    // Found nowhere else in the suite, because the hosts of other tests send to this receiver too
    private const string Name = "Zuleica Quaresma";
    private const string Company = "41425364000109";
    private const string CompanyWritten = "41.425.364/0001-09";
    private const string Licence = "41526374859";
    private const string Email = "zuleica@telemetry.example";
    private const string Plate = "TLM4X41";
    private const string Key = "key-of-zuleica-41";

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task No_personal_data_and_no_secret_leaves()
    {
        await using var receiver = await Receiver.StartAsync();
        await using var provider = await StartProviderAsync();
        var spans = new KeptSpans();
        Guid driver;
        List<string> photos = [];
        await using (var host = api.NewHost(b => b
            .UseSetting("Authentication:MetadataAddress", $"{provider.Urls.Single()}/realms/suite/.well-known/openid-configuration")
            .UseSetting("Authentication:RequireHttpsMetadata", "false")
            .SendsTelemetryTo(receiver.Url, spans)
            .ConfigureTestServices(services =>
            {
                // the calls to the provider go through the network, as in the product
                services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options => options.BackchannelHttpHandler = null);
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(new FixedClock(new DateTimeOffset(ApiFixture.Today.AddHours(12), TimeSpan.Zero)));
            })))
        {
            using var client = Tells(host.CreateClient()).SignIn(Token());
            using var other = Tells(host.CreateClient()).SignIn(Token(subject: TestIssuer.Person(2)));
            using var nobody = Tells(host.CreateClient()).SignIn(null);
            object SignUp(string company) => new { name = Name, cnpj = company, birthDate = "1990-05-15", cnhNumber = Licence, cnhType = "A" };

            var signedUp = await client.PostAsync("/api/drivers", SignUp(CompanyWritten));
            signedUp.AssertCreated();
            driver = signedUp.Id;
            Assert.Equal(HttpStatusCode.Conflict, (await other.PostAsync("/api/drivers", SignUp(Company))).Status);

            for (var i = 0; i < 2; i++)
            {
                await client.SendPhotoAsync(driver);
                photos.AddRange(await api.PhotosOfAsync(driver));
            }
            Assert.Equal(2, photos.Distinct().Count());
            Assert.Equal(HttpStatusCode.OK, (await client.ReadAsync($"/api/drivers/{driver}/cnh-image")).Status);

            Assert.Equal(HttpStatusCode.OK, (await client.ReadAsync($"/api/drivers/{driver}")).Status);
            Assert.Equal(HttpStatusCode.OK, (await client.ReadAsync($"/api/drivers/by-identifier/{driver}")).Status);
            var motorcycle = await client.RegisterMotorcycleAsync(plate: Plate);
            Assert.Equal(1, (await client.ReadAsync($"/api/admin/motorcycles?plate={Plate}")).Data.GetProperty("total").GetInt32());

            client.DefaultRequestHeaders.Add("Idempotency-Key", Key);
            var rental = await client.RentAsync(motorcycle.Id);
            rental.AssertCreated();
            client.DefaultRequestHeaders.Remove("Idempotency-Key");
            client.DefaultRequestHeaders.Add("Idempotency-Key", $"{Key}-return");
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/rentals/{rental.Id}/return", new { returnDate = "2030-06-18" })).Status);

            Assert.Equal(HttpStatusCode.NotFound, (await client.ReadAsync($"/api/nothing/{Company}?mail={Email}")).Status);
            Assert.Equal(HttpStatusCode.Unauthorized, (await nobody.SignIn(Token(ended: true)).ReadAsync("/api/motorcycles/available")).Status);
            nobody.SignIn(null);
            Assert.Equal(HttpStatusCode.NoContent, (await api.SendEventAsync(SignedEvents.Paid(rental.Id), client: nobody)).Status);
            var forged = api.EventRequest(SignedEvents.Paid(rental.Id), id: "evt_b");
            forged.Headers.Remove("webhook-signature");
            forged.Headers.Add("webhook-signature", "v1,AAAA");
            Assert.Equal(HttpStatusCode.BadRequest, (await api.SendAsync(forged, nobody)).Status);
            // spans leave in the order they end, so with the last request everything before it is there
            await Eventually.TrueAsync(() => Task.FromResult(receiver.Count(PaymentWebhookEndpoint.Path) >= 2), "the two events at the receiver");
        }

        Assert.True(receiver.Has("INSERT INTO \"Drivers\"") && receiver.Has("api/drivers/{id}"), "the work was recorded");
        int[] called = [new Uri(provider.Urls.Single()).Port, api.Photos.Uri.Port];
        Assert.All(called, port => Assert.Contains(spans.All, s => s.Source.Name == "System.Net.Http" && Equals(s.GetTagItem("server.port"), port)));

        var database = new NpgsqlConnectionStringBuilder(api.ConnectionString);
        (string What, string Text)[] secrets =
        [
            ("the name", Name), ("the company number", Company), ("the company number as written", CompanyWritten), ("the licence", Licence),
            ("the e-mail", Email), ("the plate", Plate), ("the key of the request", Key), ("a token", "eyJ"), ("the signature", "v1,"),
            ("the password of the database", database.Password!), ("a connection string", "Username="), ("the secret of the events", api.WebhookSecret),
            ("the key of the storage", api.StorageConnectionString.Split("AccountKey=")[1].Split(';')[0]), ("the driver", driver.ToString()),
            .. photos.Select(photo => ("a photo", photo.Split('/')[^1]))
        ];
        var left = secrets.Where(s => receiver.Has(s.Text)).Select(s => s.What).Distinct().ToList();
        Assert.True(left.Count == 0, $"left the process: {string.Join(", ", left)}");
    }

    [Fact]
    public async Task An_exception_of_the_database_leaves_its_type_and_no_value()
    {
        await using var receiver = await Receiver.StartAsync();
        using var somebody = api.Person(2);
        var other = new AnotherRequestBeforeTheSave(async () => (await somebody.SignUpDriverAsync(cnpj: Company)).AssertCreated());
        // The worst case: PostgreSQL tells the row it refused
        await using (var host = api.NewHost(b => b
            .UseSetting("ConnectionStrings:DefaultConnection", $"{api.ConnectionString};Include Error Detail=true")
            .SendsTelemetryTo(receiver.Url)
            .ConfigureTestServices(services => services
                .AddSingleton<IStartupFilter, CommandsThatFail>()
                .ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(other)))))
        {
            using var client = host.CreateClient();
            (await client.SignUpDriverAsync(cnpj: Company, cnhNumber: Licence)).AssertRefused("CNPJ already exists");
            Assert.True(other.Played);
            await Eventually.TrueAsync(
                () => Task.FromResult(receiver.Count("Npgsql.PostgresException") >= 2 && receiver.Has(typeof(InvalidDataException).FullName!)),
                "the exceptions at the receiver");
        }

        Assert.False(receiver.Has(Company), "the company number left the process");
    }

    /// <summary>Inside the request: two commands whose exceptions quote the value they were given, one of PostgreSQL and one of the client.</summary>
    private sealed class CommandsThatFail : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, rest) =>
            {
                var connection = new NpgsqlConnection(context.RequestServices.GetRequiredService<IConfiguration>().GetConnectionString("DefaultConnection"));
                await using (connection)
                {
                    await connection.OpenAsync();
                    await using var cast = new NpgsqlCommand("SELECT $1::text::uuid", connection) { Parameters = { new() { Value = Company } } };
                    await Assert.ThrowsAsync<PostgresException>(() => cast.ExecuteScalarAsync());
                    await using var write = new NpgsqlCommand("SELECT $1::bytea", connection) { Parameters = { new() { Value = new Unreadable() } } };
                    await Assert.ThrowsAnyAsync<Exception>(() => write.ExecuteScalarAsync());
                }
                await rest(context);
            });
            next(app);
        };
    }

    private sealed class Unreadable() : MemoryStream(new byte[100_000])
    {
        public override int Read(byte[] buffer, int offset, int count) => throw new InvalidDataException(Company);
        public override int Read(Span<byte> buffer) => throw new InvalidDataException(Company);
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => throw new InvalidDataException(Company);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => throw new InvalidDataException(Company);
        public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken) => throw new InvalidDataException(Company);
    }

    private string Token(string subject = TestIssuer.Subject, bool ended = false) => api.Issuer.Token(["admin", "driver"], token =>
    {
        token.Claims["name"] = Name;
        token.Claims["email"] = Email;
        if (ended) token.Expires = DateTime.UtcNow.AddHours(-1);
    }, subject);

    /// <summary>A client that writes personal data where a program writes what it wants.</summary>
    private static HttpClient Tells(HttpClient client)
    {
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue($"({Email})"));
        client.DefaultRequestHeaders.Add("traceparent", "00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01");
        client.DefaultRequestHeaders.Add("tracestate", $"mail={Email}");
        client.DefaultRequestHeaders.Add("baggage", $"mail={Email}");
        return client;
    }

    /// <summary>The identity provider of the suite behind the real web server.</summary>
    private Task<WebApplication> StartProviderAsync()
    {
        var issuer = new HttpMessageInvoker(api.Issuer, disposeHandler: false);
        return RealWebServer.StartAsync(async http =>
        {
            using var answer = await issuer.SendAsync(new HttpRequestMessage(HttpMethod.Get, $"https://issuer.test{http.Request.Path}"), http.RequestAborted);
            var body = await answer.Content.ReadAsStringAsync(http.RequestAborted);
            await http.Response.WriteAsync(body.Replace("https://issuer.test/realms/suite/keys", $"http://{http.Request.Host}/realms/suite/keys"));
        });
    }
}
