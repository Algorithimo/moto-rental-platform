using System.Net;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.IntegrationTests.Support;
using Npgsql;

namespace MotorcycleRental.IntegrationTests;

[Collection(ApiCollection.Name)]
public class DriverSignUpTests(ApiFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task A_driver_who_signs_up_is_stored_and_can_be_read_back()
    {
        var created = await api.Client.SignUpDriverAsync(cnhType: "A");

        created.AssertCreated();

        var read = await api.Client.ReadAsync($"/api/drivers/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, read.Status);
        Assert.Equal("12345678000195", read.Data.GetProperty("cnpj").GetString());
        Assert.Equal("A", read.Data.GetProperty("cnhType").GetString());
        Assert.Equal("1990-05-15T00:00:00", read.Data.GetProperty("birthDate").GetString());

        var stored = await api.OnDatabaseAsync(db => db.Drivers.AsNoTracking().SingleAsync());
        Assert.Equal(new DateTime(1990, 5, 15), stored.BirthDate);
        Assert.Equal("12345678901", stored.CNH.Number);
        Assert.Equal(CNHType.A, stored.CNHType);
    }

    [Fact]
    public async Task A_second_driver_with_the_same_company_number_is_refused()
    {
        await api.Client.SignUpDriverAsync(identifier: "DRV-001", cnpj: "12345678000195", cnhNumber: "12345678901");

        var second = await api.Person(2).SignUpDriverAsync(identifier: "DRV-002", cnpj: "12345678000195", cnhNumber: "10987654321");

        second.AssertRefused("CNPJ already exists");
        Assert.Equal(1, await api.OnDatabaseAsync(db => db.Drivers.CountAsync()));
    }

    [Theory]
    [InlineData("12345678000195", "10987654321")]
    [InlineData("98765432000110", "12345678901")]
    public async Task The_database_itself_refuses_a_repeated_company_number_or_licence_number(string cnpj, string cnh)
    {
        var birth = new DateTime(1990, 5, 15);

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => api.OnDatabaseAsync(async db =>
        {
            db.Drivers.Add(new Driver(TestIssuer.Person(1), "Driver One", "12345678000195", birth, "12345678901", CNHType.A, ApiFixture.Today));
            db.Drivers.Add(new Driver(TestIssuer.Person(2), "Driver Two", cnpj, birth, cnh, CNHType.A, ApiFixture.Today));
            await db.SaveChangesAsync();
        }));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_sign_up_without_a_licence_category_is_refused_and_nothing_is_stored(bool sentAsNull)
    {
        object request = sentAsNull
            ? new { identifier = "DRV-001", name = "Driver One", cnpj = "12345678000195", birthDate = "1990-05-15", cnhNumber = "12345678901", cnhType = (string?)null }
            : new { identifier = "DRV-001", name = "Driver One", cnpj = "12345678000195", birthDate = "1990-05-15", cnhNumber = "12345678901" };

        var answer = await api.Client.PostAsync("/api/drivers", request);

        answer.AssertInvalid("cnhType", "CNH type is required: A, B or AB");
        Assert.Equal(0, await api.OnDatabaseAsync(db => db.Drivers.CountAsync()));
    }

    [Theory]
    [InlineData("A", CNHType.A)]
    [InlineData("B", CNHType.B)]
    [InlineData("AB", CNHType.AB)]
    public async Task A_sign_up_with_each_known_category_is_stored_with_it(string sent, CNHType stored)
    {
        var created = await api.Client.SignUpDriverAsync(cnhType: sent);

        created.AssertCreated();
        Assert.Equal(stored, (await api.OnDatabaseAsync(db => db.Drivers.AsNoTracking().SingleAsync())).CNHType);
    }

    [Theory]
    [InlineData("cnpj", "\u0661\u0662\u0663\u0664\u0665\u0666\u0667\u0668\u0660\u0660\u0660\u0661\u0669\u0665")]
    [InlineData("cnpj", "\uFF11\uFF12\uFF13\uFF14\uFF15\uFF16\uFF17\uFF18\uFF10\uFF10\uFF10\uFF11\uFF19\uFF15")]
    [InlineData("cnpj", "1234567800019\u0665")]
    [InlineData("cnhNumber", "\u0661\u0662\u0663\u0664\u0665\u0666\u0667\u0668\u0669\u0660\u0661")]
    [InlineData("cnhNumber", "\uFF11\uFF12\uFF13\uFF14\uFF15\uFF16\uFF17\uFF18\uFF19\uFF10\uFF11")]
    [InlineData("cnhNumber", "1234567890\u0661")]
    public async Task A_registered_number_written_in_other_digits_is_refused_on_its_field(string field, string typed)
    {
        await api.Client.SignUpDriverAsync(identifier: "DRV-001", cnpj: "12345678000195", cnhNumber: "12345678901");
        var company = field == "cnpj";

        var second = await api.Person(2).SignUpDriverAsync(identifier: "DRV-002",
            cnpj: company ? typed : "98765432000110", cnhNumber: company ? "10987654321" : typed);

        second.AssertInvalid(field, company ? "CNPJ must have 14 digits" : "CNH must have 11 digits");
        Assert.Equal(1, await api.OnDatabaseAsync(db => db.Drivers.CountAsync()));
    }

    [Fact]
    public async Task A_driver_stored_with_other_digits_is_read_and_goes_on_renting()
    {
        const string company = "\u0661\u0662\u0663\u0664\u0665\u0666\u0667\u0668\u0660\u0660\u0660\u0661\u0669\u0665";
        const string licence = "\u0661\u0662\u0663\u0664\u0665\u0666\u0667\u0668\u0669\u0660\u0661";
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await api.Client.SignUpDriverAsync();
        var rental = await api.Client.RentAsync(driver.Id, motorcycle.Id);
        rental.AssertCreated();
        // as it was stored before #208; the sign-up no longer accepts it
        await api.OnDatabaseAsync(db => db.Database.ExecuteSqlAsync($"""UPDATE "Drivers" SET "CNPJ" = {company}, "CNHNumber" = {licence}"""));

        foreach (var path in new[] { $"/api/drivers/{driver.Id}", $"/api/drivers/by-identifier/{driver.Id}" })
        {
            var read = await api.Client.ReadAsync(path);
            Assert.Equal(HttpStatusCode.OK, read.Status);
            Assert.Equal(company, read.Data.GetProperty("cnpj").GetString());
            Assert.Equal(licence, read.Data.GetProperty("cnhNumber").GetString());
        }
        Assert.Equal(HttpStatusCode.OK, (await api.Client.ReadAsync($"/api/rentals/{rental.Id}")).Status);
        var date = new { returnDate = "2030-06-18" };
        Assert.Equal(HttpStatusCode.OK, (await api.Client.PostAsync($"/api/rentals/{rental.Id}/simulate-return", date)).Status);
        Assert.Equal(HttpStatusCode.OK, (await api.Client.PostAsync($"/api/rentals/{rental.Id}/return", date)).Status);
        (await api.Client.RentAsync(driver.Id, motorcycle.Id)).AssertCreated();
    }

    [Theory]
    [InlineData("cnpj", "12345678000195")]
    [InlineData("cnpj", "12.345.678/0001-95")]
    [InlineData("cnpj", "12345678000195\u0665")]
    [InlineData("cnhNumber", "12345678901")]
    [InlineData("cnhNumber", "123.456.789-01")]
    [InlineData("cnhNumber", "12345678901\u0661")]
    public async Task A_registered_number_is_refused_with_or_without_punctuation(string field, string typed)
    {
        (await api.Client.SignUpDriverAsync(identifier: "DRV-001", cnpj: "12.345.678/0001-95", cnhNumber: "123.456.789-01")).AssertCreated();
        var stored = await api.OnDatabaseAsync(db => db.Drivers.AsNoTracking().SingleAsync());
        Assert.Equal("12345678000195", stored.CNPJ.Value);
        Assert.Equal("12345678901", stored.CNH.Number);
        var company = field == "cnpj";

        var second = await api.Person(2).SignUpDriverAsync(identifier: "DRV-002",
            cnpj: company ? typed : "98765432000110", cnhNumber: company ? "10987654321" : typed);

        second.AssertRefused(company ? "CNPJ already exists" : "CNH already exists");
        Assert.Equal(1, await api.OnDatabaseAsync(db => db.Drivers.CountAsync()));
    }
}
