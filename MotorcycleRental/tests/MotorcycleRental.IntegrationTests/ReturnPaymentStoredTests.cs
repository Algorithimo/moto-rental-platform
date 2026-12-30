using System.Data.Common;
using System.Net;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.IntegrationTests.Support;
using Npgsql;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// What a return leaves to be charged, with no worker running. The rental of 7 days is created on 10 June 2030, starts
/// on the 11th and is expected back on the 18th.
/// </summary>
[Collection(ApiCollection.Name)]
public class ReturnPaymentStoredTests(ApiFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private async Task<Guid> RentAsync()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        await api.Client.SignUpWithPhotoAsync();
        var rental = await api.Client.RentAsync(motorcycle.Id);
        rental.AssertCreated();
        return rental.Id;
    }

    private Task<List<Payment>> PaymentsAsync() => api.OnDatabaseAsync(db => db.Payments.AsNoTracking().ToListAsync());

    [Theory]
    [InlineData("2030-06-18", 210, 21000)]
    [InlineData("2030-06-14", 114, 11400)]
    public async Task A_return_is_stored_with_a_payment_of_the_amount_it_answered(string day, int amount, long cents)
    {
        var rental = await RentAsync();

        var returned = await api.Client.PostAsync($"/api/rentals/{rental}/return", new { returnDate = day });

        Assert.Equal((HttpStatusCode.OK, amount), (returned.Status, returned.Amount("finalAmount")));
        var payment = Assert.Single(await PaymentsAsync());
        Assert.Equal((rental, cents, PaymentStatus.Waiting), (payment.RentalId, payment.AmountInCents, payment.Status));
        Assert.Equal((0, (string?)null, (DateTime?)null), (payment.Attempts, payment.LastError, payment.AcceptedAt));
        Assert.InRange(payment.NextAttemptAt, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddSeconds(5));
    }

    private async Task AssertActiveWithNoPaymentAsync()
    {
        Assert.Equal(RentalStatus.Active, (await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync())).Status);
        Assert.Empty(await PaymentsAsync());
    }

    [Fact]
    public async Task A_simulated_or_refused_return_leaves_no_payment()
    {
        var rental = await RentAsync();
        var anotherDriver = api.DriverNumber(2);
        await anotherDriver.SignUpWithPhotoAsync(cnpj: "98765432000110", cnhNumber: "10987654321");
        var path = $"/api/rentals/{rental}/return";

        Assert.Equal(HttpStatusCode.OK, (await api.Client.PostAsync($"/api/rentals/{rental}/simulate-return", new { returnDate = "2030-06-18" })).Status);
        (await api.Client.PostAsync(path, new { })).AssertInvalid("returnDate", "Return date is required");
        (await api.Client.PostAsync(path, new { returnDate = "2030-06-09" })).AssertRefused("Return date cannot be before the rental start date");
        (await anotherDriver.PostAsync(path, new { returnDate = "2030-06-18" })).AssertNotFound("Rental not found");
        await AssertActiveWithNoPaymentAsync();

        // On the 14th the 12th is after the start and before today
        await using var host = api.HostAt("2030-06-14T12:00:00Z");
        using var later = host.CreateClient();
        (await later.PostAsync(path, new { returnDate = "2030-06-12" })).AssertRefused("Return date cannot be before today. Send today's date");
        await AssertActiveWithNoPaymentAsync();

        Assert.Equal(HttpStatusCode.OK, (await api.Client.PostAsync(path, new { returnDate = "2030-06-14" })).Status);
        (await api.Client.PostAsync(path, new { returnDate = "2030-06-18" })).AssertRefused("Rental is not active");
        Assert.Equal(11400, Assert.Single(await PaymentsAsync()).AmountInCents);
    }

    [Fact]
    public async Task An_amount_sent_by_the_client_changes_nothing()
    {
        var rental = await RentAsync();

        var returned = await api.Client.PostAsync($"/api/rentals/{rental}/return",
            new { returnDate = "2030-06-18", finalAmount = 1, amount = 1, amountInCents = 1 });

        Assert.Equal((HttpStatusCode.OK, 210m), (returned.Status, returned.Amount("finalAmount")));
        Assert.Equal(21000, Assert.Single(await PaymentsAsync()).AmountInCents);
    }

    [Fact]
    public async Task When_the_payment_cannot_be_stored_the_return_is_not_stored_either_and_can_be_repeated()
    {
        var rental = await RentAsync();
        var firstFails = new FirstPaymentFails();
        await using var host = api.NewHost(b => b.ConfigureTestServices(services =>
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(firstFails))));
        using var client = host.CreateClient();

        var failed = await client.PostAsync($"/api/rentals/{rental}/return", new { returnDate = "2030-06-18" });

        failed.AssertProblem(HttpStatusCode.InternalServerError, "An error occurred while processing your request");
        await AssertActiveWithNoPaymentAsync();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/rentals/{rental}/return", new { returnDate = "2030-06-18" })).Status);
        Assert.Single(await PaymentsAsync());
    }

    private sealed class FirstPaymentFails : DbCommandInterceptor
    {
        private int _failed;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default) =>
            command.CommandText.Contains("INSERT INTO \"Payments\"", StringComparison.Ordinal) && Interlocked.Exchange(ref _failed, 1) == 0
                ? throw new NpgsqlException("The database refused the payment")
                : ValueTask.FromResult(result);
    }

    [Fact]
    public async Task The_payment_costs_the_return_one_trip_to_the_database_and_no_more()
    {
        var rental = await RentAsync();
        var trips = new DatabaseTrips();
        await using var host = api.NewHost(b => b.ConfigureTestServices(services =>
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(trips.Interceptors))));
        using var client = host.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/rentals/{rental}/return", new { returnDate = "2030-06-18" })).Status);

        // Before #320 it was "SELECT", "UPDATE Rentals": a save of one statement has no transaction around it, a save of
        // two has one, and its COMMIT is the trip
        Assert.Equal(["SELECT Rentals, Motorcycles, Drivers", "INSERT Payments, Rentals", "COMMIT"], trips.Take());
    }
}
