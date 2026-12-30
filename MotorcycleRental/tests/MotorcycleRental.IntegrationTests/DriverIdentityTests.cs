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

    private const string AlreadyRegistered = "You are already registered as a driver";

    private Task<int> DriversAsync() => api.OnDatabaseAsync(db => db.Drivers.CountAsync());

    /// <summary>With new numbers, and with numbers that belong to another driver: she does not learn that they exist.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_person_who_is_a_driver_is_told_so_at_a_second_sign_up(bool numbersOfAnotherDriver)
    {
        (await _ana.PostAsync("/api/drivers", SignUp())).AssertCreated();
        if (numbersOfAnotherDriver) (await _bruno.PostAsync("/api/drivers", SignUp(CompanyOfBruno, LicenceOfBruno))).AssertCreated();

        var second = await _ana.PostAsync("/api/drivers", SignUp(CompanyOfBruno, LicenceOfBruno));

        second.AssertRefused(AlreadyRegistered);
        Assert.Equal(numbersOfAnotherDriver ? 2 : 1, await DriversAsync());
    }

    /// <summary>The first was stored and its answer did not arrive.</summary>
    [Fact]
    public async Task A_repeated_sign_up_is_told_the_person_is_a_driver_and_the_registration_can_be_read()
    {
        var lost = await _ana.PostAsync("/api/drivers", SignUp());

        (await _ana.PostAsync("/api/drivers", SignUp())).AssertRefused(AlreadyRegistered);

        Assert.Equal(lost.Id, (await _ana.ReadAsync($"/api/drivers/{lost.Id}")).Id);
        Assert.Equal(1, await DriversAsync());
    }

    [Theory]
    [InlineData(CompanyOfAna, LicenceOfBruno, "CNPJ already exists")]
    [InlineData(CompanyOfBruno, LicenceOfAna, "CNH already exists")]
    public async Task The_document_of_another_driver_is_still_refused(string cnpj, string cnhNumber, string refusal)
    {
        (await _ana.PostAsync("/api/drivers", SignUp())).AssertCreated();

        (await _bruno.PostAsync("/api/drivers", SignUp(cnpj, cnhNumber))).AssertRefused(refusal);

        Assert.Equal(1, await DriversAsync());
    }
}
