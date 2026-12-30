using System.Net;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Entities;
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

        Assert.Equal(lost.Id, (await _ana.ReadAsync("/api/drivers/me")).Id);
        Assert.Equal(1, await DriversAsync());
    }

    [Theory]
    [InlineData(CompanyOfAna, LicenceOfBruno, "CNPJ already exists")]
    [InlineData(CompanyOfBruno, LicenceOfAna, "CNH already exists")]
    public async Task The_document_of_another_driver_is_still_refused(string cnpj, string cnhNumber, string refusal)
    {
        (await _ana.PostAsync("/api/drivers", SignUp())).AssertCreated();

        (await _bruno.PostAsync("/api/drivers", SignUp(cnpj, cnhNumber))).AssertRefused(refusal);

        (await _bruno.ReadAsync("/api/drivers/me")).AssertNotFound("Driver not found");
        Assert.Equal(1, await DriversAsync());
    }

    private const string RegisterFirst = "Register as a driver before renting";

    private Task<List<Rental>> RentalsAsync() => api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().ToListAsync());

    [Fact]
    public async Task A_rental_is_of_who_signed_in()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await _ana.SignUpWithPhotoAsync();

        var rental = await _ana.PostAsync("/api/rentals", new { motorcycleId = motorcycle.Id, plan = "Days7" });

        rental.AssertCreated();
        Assert.Equal(driver.Id, rental.Data.GetProperty("driverId").GetGuid());
        Assert.Equal(driver.Id, Assert.Single(await RentalsAsync()).DriverId);
    }

    /// <summary>What a client of before sends: the id of another driver, or something that is not even an id.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_driver_id_that_is_sent_is_ignored(bool ofAnotherDriver)
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var ana = await _ana.SignUpWithPhotoAsync();
        var bruno = await _bruno.SignUpDriverAsync(cnpj: CompanyOfBruno, cnhNumber: LicenceOfBruno);

        var rental = await _ana.PostAsync("/api/rentals",
            new { driverId = ofAnotherDriver ? bruno.Id.ToString() : "abc", motorcycleId = motorcycle.Id, plan = "Days7" });

        rental.AssertCreated();
        Assert.Equal(ana.Id, Assert.Single(await RentalsAsync()).DriverId);
    }

    /// <summary>The driver is told first, so the motorcycle may exist or not.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Who_is_not_a_driver_is_told_to_register_before_renting(bool motorcycleExists)
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        (await _ana.SignUpDriverAsync()).AssertCreated();

        var refused = await _bruno.PostAsync("/api/rentals", new { motorcycleId = motorcycleExists ? motorcycle.Id : Guid.NewGuid(), plan = "Days7" });

        refused.AssertRefused(RegisterFirst);
        Assert.Empty(await RentalsAsync());
    }

    [Fact]
    public async Task A_driver_finds_their_registration_with_the_sign_in_alone()
    {
        await _bruno.SignUpDriverAsync(cnpj: CompanyOfBruno, cnhNumber: LicenceOfBruno);
        var created = await _ana.SignUpWithPhotoAsync();

        var found = await _ana.ReadAsync("/api/drivers/me");

        Assert.Equal(HttpStatusCode.OK, found.Status);
        Assert.Equal(("Driver One", $"/api/drivers/{created.Id}/cnh-image"),
            (found.Data.GetProperty("name").GetString(), found.Data.GetProperty("cnhImageUrl").GetString()));
        var byIdentifier = await _ana.ReadAsync($"/api/drivers/by-identifier/{created.Data.GetProperty("identifier").GetString()}");
        Assert.Equal((await _ana.ReadAsync($"/api/drivers/{created.Id}")).Data.GetRawText(), found.Data.GetRawText());
        Assert.Equal(found.Data.GetRawText(), byIdentifier.Data.GetRawText());
        Assert.Equal(created.Id, found.Id);
    }

    [Fact]
    public async Task Who_is_not_registered_finds_none()
    {
        (await _ana.SignUpDriverAsync()).AssertCreated();

        (await _bruno.ReadAsync("/api/drivers/me")).AssertNotFound("Driver not found");
    }

    /// <summary>Two drivers as they were stored before there was a sign-in, one of them renting.</summary>
    [Fact]
    public async Task A_driver_stored_with_no_person_is_read_by_the_administrator_only_and_claimed_by_nobody()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        using var first = api.Person(5);
        using var second = api.Person(6);
        var renting = await first.SignUpWithPhotoAsync();
        var idle = await second.SignUpDriverAsync(cnpj: "11222333000181", cnhNumber: "11122233344");
        var rental = await first.RentAsync(motorcycle.Id);
        rental.AssertCreated();
        await api.OnDatabaseAsync(db => db.Database.ExecuteSqlAsync($"""UPDATE "Drivers" SET "Subject" = NULL"""));
        using var carla = api.Person(3, roles: "admin");

        foreach (var path in new[] { $"/api/drivers/{renting.Id}", $"/api/drivers/{idle.Id}", $"/api/rentals/{rental.Id}" })
        {
            Assert.Equal(HttpStatusCode.OK, (await carla.ReadAsync(path)).Status);
            Assert.Equal(HttpStatusCode.NotFound, (await _ana.ReadAsync(path)).Status);
        }

        (await _bruno.PostAsync("/api/drivers", SignUp(cnhNumber: LicenceOfBruno))).AssertRefused("CNPJ already exists");
        Assert.Equal(2, await api.OnDatabaseAsync(db => db.Drivers.CountAsync(d => d.Subject == null)));
        Assert.Equal(2, await DriversAsync());
    }
}
