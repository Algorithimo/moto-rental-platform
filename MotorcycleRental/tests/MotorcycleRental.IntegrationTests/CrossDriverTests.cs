using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// A driver sees and changes only what is theirs (#29, D150 and D210). Ana is person 1 and Bruno is person 2, each with
/// the role of a driver; Carla administers; Duda has both roles.
/// </summary>
[Collection(ApiCollection.Name)]
public class CrossDriverTests(ApiFixture api) : IAsyncLifetime
{
    private const string UnknownId = "11111111-1111-1111-1111-111111111111";
    private const string DriverNotFound = "Driver not found", RentalNotFound = "Rental not found";

    private readonly HttpClient _ana = api.DriverNumber(1);
    private readonly HttpClient _bruno = api.DriverNumber(2);

    private static string PhotosOf(Guid driver) => Path.Combine(Directory.GetCurrentDirectory(), "temp-storage", "cnh", driver.ToString());

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _ana.Dispose();
        _bruno.Dispose();
        return ValueTask.CompletedTask;
    }

    /// <summary>Each address with an id that a driver may call, and what a client is told of an id that does not exist.</summary>
    public static TheoryData<string, string, string> Rows => new()
    {
        { "GET", "/api/drivers/{id}", DriverNotFound },
        { "GET", "/api/drivers/by-identifier/{identifier}", DriverNotFound },
        { "POST", "/api/drivers/{id}/cnh-image", DriverNotFound },
        { "GET", "/api/rentals/{id}", RentalNotFound },
        { "GET", "/api/rentals/driver/{driverId}", DriverNotFound },
        { "POST", "/api/rentals/{id}/simulate-return", RentalNotFound },
        { "POST", "/api/rentals/{id}/return", RentalNotFound },
    };

    /// <summary>Ana and Bruno, both registered, and the active rental of each.</summary>
    private async Task<(Guid Ana, Guid RentalOfAna, Guid Bruno, Guid RentalOfBruno)> StoreAsync()
    {
        var ana = await _ana.SignUpDriverAsync();
        var bruno = await _bruno.SignUpDriverAsync(cnpj: "98765432000110", cnhNumber: "10987654321");
        var rentalOfAna = await _ana.RentAsync((await api.Client.RegisterMotorcycleAsync(plate: "XYZ9K88", identifier: "MOTO-002")).Id);
        var rentalOfBruno = await _bruno.RentAsync((await api.Client.RegisterMotorcycleAsync()).Id);
        rentalOfAna.AssertCreated();
        rentalOfBruno.AssertCreated();
        return (ana.Id, rentalOfAna.Id, bruno.Id, rentalOfBruno.Id);
    }

    /// <summary>A request that is right in everything but, maybe, the id.</summary>
    private static async Task<Answer> SendAsync(HttpClient client, string method, string address, string id)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), System.Text.RegularExpressions.Regex.Replace(address, @"\{[^}]+\}", id));
        if (address.EndsWith("cnh-image", StringComparison.Ordinal))
            request.Content = new MultipartFormDataContent { { new ByteArrayContent([1, 2, 3]), "file", "licence.png" } };
        else if (method == "POST")
            request.Content = new StringContent("""{"returnDate":"2030-06-18"}""", Encoding.UTF8, "application/json");
        return await Answer.FromAsync(await client.SendAsync(request, TestContext.Current.CancellationToken));
    }

    /// <summary>The whole answer but the id of the request.</summary>
    private static string Compared(Answer answer) => $"{(int)answer.Status} {answer.MediaType} {answer.Location} "
        + string.Join(",", answer.Body.EnumerateObject().Where(m => m.Name != "traceId").Select(m => $"{m.Name}={m.Value}"));

    private static bool IsAboutARental(string address) => address.StartsWith("/api/rentals/{id}", StringComparison.Ordinal);

    [Theory]
    [MemberData(nameof(Rows))]
    public async Task What_belongs_to_another_driver_answers_as_an_id_that_does_not_exist(string method, string address, string sentence)
    {
        var stored = await StoreAsync();

        var ofBruno = await SendAsync(_ana, method, address, (IsAboutARental(address) ? stored.RentalOfBruno : stored.Bruno).ToString());
        var unknown = await SendAsync(_ana, method, address, UnknownId);

        unknown.AssertNotFound(sentence);
        Assert.Equal(Compared(unknown), Compared(ofBruno));
    }

    [Fact]
    public async Task An_attempt_on_another_driver_changes_nothing()
    {
        var stored = await StoreAsync();

        foreach (var row in Rows.Select(row => row.Data).Where(row => row.Item1 == "POST"))
            await SendAsync(_ana, row.Item1, row.Item2, (IsAboutARental(row.Item2) ? stored.RentalOfBruno : stored.Bruno).ToString());

        Assert.False(Directory.Exists(PhotosOf(stored.Bruno)), "a photo of Bruno was stored");
        Assert.Null((await api.OnDatabaseAsync(db => db.Drivers.AsNoTracking().SingleAsync(d => d.Id == stored.Bruno))).CNHImageUrl);
        var rental = await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync(r => r.Id == stored.RentalOfBruno));
        Assert.Equal((RentalStatus.Active, null), (rental.Status, rental.FinalAmount));
    }

    /// <summary>An endpoint with an id that comes later has no row, and this test asks for one.</summary>
    [Fact]
    public void Every_address_a_driver_calls_with_an_id_has_a_row()
    {
        var called = AuthorizationMatrixTests.Matrix.Select(row => row.Data)
            .Where(row => row.Item2.Contains('{') && row.Item4 != "403")
            .Select(row => $"{row.Item1} {row.Item2}");

        Assert.Equal(called.Order(StringComparer.Ordinal), Rows.Select(row => $"{row.Data.Item1} {row.Data.Item2}").Order(StringComparer.Ordinal));
    }
}
