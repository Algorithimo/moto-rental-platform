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

        Assert.Equal(HttpStatusCode.OK, created.Status);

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

        var second = await api.Client.SignUpDriverAsync(identifier: "DRV-002", cnpj: "12345678000195", cnhNumber: "10987654321");

        Assert.Equal(HttpStatusCode.BadRequest, second.Status);
        Assert.Equal(["CNPJ already exists"], second.Errors);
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
            db.Drivers.Add(new Driver("DRV-001", "Driver One", "12345678000195", birth, "12345678901", CNHType.A, ApiFixture.Today));
            db.Drivers.Add(new Driver("DRV-002", "Driver Two", cnpj, birth, cnh, CNHType.A, ApiFixture.Today));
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

        Assert.Equal(HttpStatusCode.BadRequest, answer.Status);
        Assert.Equal(["CNH type is required: A, B or AB"], answer.Errors);
        Assert.Equal(0, await api.OnDatabaseAsync(db => db.Drivers.CountAsync()));
    }

    [Theory]
    [InlineData("A", CNHType.A)]
    [InlineData("B", CNHType.B)]
    [InlineData("AB", CNHType.AB)]
    public async Task A_sign_up_with_each_known_category_is_stored_with_it(string sent, CNHType stored)
    {
        var created = await api.Client.SignUpDriverAsync(cnhType: sent);

        Assert.Equal(HttpStatusCode.OK, created.Status);
        Assert.Equal(stored, (await api.OnDatabaseAsync(db => db.Drivers.AsNoTracking().SingleAsync())).CNHType);
    }
}
