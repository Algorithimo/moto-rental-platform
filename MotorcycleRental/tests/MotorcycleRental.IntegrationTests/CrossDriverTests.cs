using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// A driver sees and changes only what is theirs (#29, D150 and D214). Ana is person 1 and Bruno is person 2, each with
/// the role of a driver; Carla administers; Duda has both roles.
/// </summary>
[Collection(ApiCollection.Name)]
public class CrossDriverTests(ApiFixture api) : IAsyncLifetime
{
    private const string UnknownId = "11111111-1111-1111-1111-111111111111";
    private const string DriverNotFound = "Driver not found", RentalNotFound = "Rental not found";

    private readonly HttpClient _ana = api.DriverNumber(1);
    private readonly HttpClient _bruno = api.DriverNumber(2);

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
        { "GET", "/api/drivers/{id}/cnh-image", DriverNotFound },
        { "GET", "/api/rentals/{id}", RentalNotFound },
        { "GET", "/api/rentals/driver/{driverId}", DriverNotFound },
        { "POST", "/api/rentals/{id}/simulate-return", RentalNotFound },
        { "POST", "/api/rentals/{id}/return", RentalNotFound },
    };

    /// <summary>Ana and Bruno, both registered, the active rental of each, and the photo of Bruno.</summary>
    private async Task<(Guid Ana, Guid RentalOfAna, Guid Bruno, Guid RentalOfBruno, string PhotoOfBruno)> StoreAsync()
    {
        var ana = await _ana.SignUpWithPhotoAsync();
        var bruno = await _bruno.SignUpWithPhotoAsync(cnpj: "98765432000110", cnhNumber: "10987654321");
        var rentalOfAna = await _ana.RentAsync((await api.Client.RegisterMotorcycleAsync(plate: "XYZ9K88", identifier: "MOTO-002")).Id);
        var rentalOfBruno = await _bruno.RentAsync((await api.Client.RegisterMotorcycleAsync()).Id);
        rentalOfAna.AssertCreated();
        rentalOfBruno.AssertCreated();
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(_bruno, "POST", "/api/drivers/{id}/cnh-image", bruno.Id.ToString())).Status);
        return (ana.Id, rentalOfAna.Id, bruno.Id, rentalOfBruno.Id, Assert.Single(await api.PhotosOfAsync(bruno.Id)));
    }

    /// <summary>A request that is right in everything but, maybe, the id.</summary>
    private static async Task<Answer> SendAsync(HttpClient client, string method, string address, string id)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), System.Text.RegularExpressions.Regex.Replace(address, @"\{[^}]+\}", id));
        if (method == "POST" && address.EndsWith("cnh-image", StringComparison.Ordinal))
            request.Content = new MultipartFormDataContent { { new ByteArrayContent(Photos.Png), "file", "licence.png" } };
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

        await AssertOnlyPhotoAsync(stored.PhotoOfBruno);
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

    private static string PathOf(string address, Guid driver, Guid rental) =>
        System.Text.RegularExpressions.Regex.Replace(address, @"\{[^}]+\}", (IsAboutARental(address) ? rental : driver).ToString());

    [Fact]
    public async Task A_driver_reaches_everything_that_is_theirs()
    {
        var driver = await _ana.SignUpWithPhotoAsync();
        var none = await _ana.ReadAsync($"/api/rentals/driver/{driver.Id}");
        Assert.Equal((HttpStatusCode.OK, 0), (none.Status, none.Data.GetProperty("total").GetInt32()));
        var rental = await _ana.RentAsync((await api.Client.RegisterMotorcycleAsync()).Id);

        Assert.Equal(driver.Id, (await _ana.ReadAsync("/api/drivers/me")).Id);
        // in the order of the rows, whose last one closes the rental
        foreach (var row in Rows.Select(row => row.Data))
        {
            var answer = await SendAsync(_ana, row.Item1, PathOf(row.Item2, driver.Id, rental.Id), "");
            Assert.True(answer.Status == HttpStatusCode.OK, $"{row.Item1} {row.Item2}: {answer}");
        }

        Assert.Equal(RentalStatus.Completed, (await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync())).Status);
        Assert.Equal(1, (await _ana.ReadAsync($"/api/rentals/driver/{driver.Id}")).Data.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task The_administrator_reads_any_driver_and_rental()
    {
        var stored = await StoreAsync();
        using var carla = api.Person(3, roles: "admin");

        foreach (var row in Rows.Select(row => row.Data))
        {
            var ofBruno = await SendAsync(carla, row.Item1, PathOf(row.Item2, stored.Bruno, stored.RentalOfBruno), "");
            var unknown = await SendAsync(carla, row.Item1, row.Item2, UnknownId);

            Assert.True(ofBruno.Status == (row.Item1 == "GET" ? HttpStatusCode.OK : HttpStatusCode.Forbidden), $"{row.Item1} {row.Item2}: {ofBruno}");
            if (row.Item1 == "GET") unknown.AssertNotFound(row.Item3);
        }

        await AssertBrunoIsAsBeforeAsync(stored.RentalOfBruno, stored.PhotoOfBruno);
    }

    [Fact]
    public async Task Who_has_both_roles_reads_any_and_changes_only_their_own()
    {
        var stored = await StoreAsync();
        using var duda = api.Person(4, roles: ["admin", "driver"]);
        var driver = await duda.SignUpWithPhotoAsync(cnpj: "11222333000181", cnhNumber: "11122233344");

        foreach (var row in Rows.Select(row => row.Data))
        {
            var answer = await SendAsync(duda, row.Item1, PathOf(row.Item2, stored.Bruno, stored.RentalOfBruno), "");
            if (row.Item1 == "GET") Assert.True(answer.Status == HttpStatusCode.OK, $"{row.Item1} {row.Item2}: {answer}");
            else answer.AssertNotFound(row.Item3);
        }

        await AssertBrunoIsAsBeforeAsync(stored.RentalOfBruno, stored.PhotoOfBruno);
        var rental = await duda.RentAsync((await api.Client.RegisterMotorcycleAsync(plate: "QWE1R23", identifier: "MOTO-003")).Id);
        Assert.Equal(driver.Id, rental.Data.GetProperty("driverId").GetGuid());
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(duda, "POST", "/api/rentals/{id}/return", rental.Id.ToString())).Status);
    }

    private async Task AssertOnlyPhotoAsync(string photo)
    {
        var driver = Guid.Parse(photo.Split('/')[1]);
        Assert.Equal(photo, await api.OnDatabaseAsync(db => db.Drivers.Where(d => d.Id == driver).Select(d => d.CNHImageUrl).SingleAsync()));
        Assert.Equal([photo], await api.PhotosOfAsync(driver));
    }

    private async Task AssertBrunoIsAsBeforeAsync(Guid rental, string photo)
    {
        Assert.Equal(RentalStatus.Active, (await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync(r => r.Id == rental))).Status);
        await AssertOnlyPhotoAsync(photo);
    }
}
