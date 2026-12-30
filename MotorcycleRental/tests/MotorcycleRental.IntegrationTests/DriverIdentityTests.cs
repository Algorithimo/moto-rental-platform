using System.Net;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// A driver is tied to the person who signed in (#29). The scenarios are the ones of
/// docs/milestone-2/029-driver-identity/plan.md: Ana is person 1, Bruno is person 2, each with the role of a driver.
/// </summary>
[Collection(ApiCollection.Name)]
public class DriverIdentityTests(ApiFixture api) : IAsyncLifetime
{
    private const string CompanyOfAna = "12345678000195", LicenceOfAna = "12345678901";
    private const string CompanyOfBruno = "98765432000110", LicenceOfBruno = "10987654321";

    private readonly HttpClient _ana = api.DriverNumber(1);
    private readonly HttpClient _bruno = api.DriverNumber(2);

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _ana.Dispose();
        _bruno.Dispose();
        return ValueTask.CompletedTask;
    }

    private static object SignUp(string cnpj = CompanyOfAna, string cnhNumber = LicenceOfAna) =>
        new { name = "Ana Lima", cnpj, birthDate = "1990-05-15", cnhNumber, cnhType = "A" };

    [Fact]
    public async Task A_sign_up_stores_who_signed_in_and_answers_a_code_made_by_the_platform()
    {
        var created = await _ana.PostAsync("/api/drivers", SignUp());

        created.AssertCreated();
        Assert.Equal(created.Id.ToString(), created.Data.GetProperty("identifier").GetString());
        Assert.DoesNotContain(TestIssuer.Person(1), created.Body.GetRawText());
        var stored = await api.OnDatabaseAsync(db => db.Drivers.AsNoTracking().SingleAsync());
        Assert.Equal((created.Id, TestIssuer.Person(1)), (stored.Id, stored.Subject));
    }

    [Fact]
    public async Task An_identifier_that_is_sent_is_ignored()
    {
        var created = await _ana.PostAsync("/api/drivers",
            new { identifier = "DRV-001", name = "Ana Lima", cnpj = CompanyOfAna, birthDate = "1990-05-15", cnhNumber = LicenceOfAna, cnhType = "A" });

        created.AssertCreated();
        Assert.Equal(created.Id.ToString(), created.Data.GetProperty("identifier").GetString());
        (await _ana.ReadAsync("/api/drivers/by-identifier/DRV-001")).AssertNotFound("Driver not found");
        Assert.Equal(HttpStatusCode.OK, (await _ana.ReadAsync($"/api/drivers/by-identifier/{created.Id}")).Status);
    }
}
