using System.Net;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// Requests sent at the same moment. Each test fires them together and counts what the API accepted and what
/// the database kept.
/// </summary>
[Collection(ApiCollection.Name)]
public class ConcurrencyTests(ApiFixture api) : IAsyncLifetime
{
    private const int Requests = 12;

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static string Describe(Answer[] answers) =>
        string.Join(" | ", answers.GroupBy(a => $"{(int)a.Status} {a.Body}").Select(g => $"{g.Count()}x {g.Key}"));

    private async Task<List<Guid>> DriversAsync(int count)
    {
        var ids = new List<Guid>();
        for (var i = 0; i < count; i++)
            ids.Add((await api.Client.SignUpDriverAsync(identifier: $"DRV-{i:000}", cnpj: $"{10000000000000 + i}", cnhNumber: $"{10000000000 + i}")).Id);
        return ids;
    }

    private async Task<List<Guid>> MotorcyclesAsync(int count)
    {
        var ids = new List<Guid>();
        for (var i = 0; i < count; i++)
            ids.Add((await api.Client.RegisterMotorcycleAsync(plate: $"ABC1D{i:00}", identifier: $"MOTO-{i:000}")).Id);
        return ids;
    }

    [Fact]
    public async Task Many_drivers_asking_for_one_motorcycle_at_the_same_moment_get_exactly_one_rental()
    {
        var motorcycle = (await MotorcyclesAsync(1)).Single();
        var drivers = await DriversAsync(Requests);

        var answers = await Together.RunAsync(drivers.Select(driver => (Func<Task<Answer>>)(() => api.Client.RentAsync(driver, motorcycle))));

        var active = await api.OnDatabaseAsync(db => db.Rentals.CountAsync(r => r.MotorcycleId == motorcycle && r.Status == RentalStatus.Active));
        Assert.True(active == 1, $"{active} active rentals for one motorcycle. Answers: {Describe(answers)}");
        Assert.Equal(1, answers.Count(a => a.IsCreated()));
        Assert.All(answers.Where(a => !a.IsCreated()), a => a.AssertRefused("Motorcycle is not available"));
    }

    [Fact]
    public async Task One_driver_asking_for_many_motorcycles_at_the_same_moment_gets_exactly_one_rental()
    {
        var driver = (await DriversAsync(1)).Single();
        var motorcycles = await MotorcyclesAsync(Requests);

        var answers = await Together.RunAsync(motorcycles.Select(motorcycle => (Func<Task<Answer>>)(() => api.Client.RentAsync(driver, motorcycle))));

        var active = await api.OnDatabaseAsync(db => db.Rentals.CountAsync(r => r.DriverId == driver && r.Status == RentalStatus.Active));
        Assert.True(active == 1, $"{active} active rentals for one driver. Answers: {Describe(answers)}");
        Assert.Equal(1, answers.Count(a => a.IsCreated()));
        Assert.All(answers.Where(a => !a.IsCreated()), a => a.AssertRefused("Driver already has an active rental"));
    }

    [Fact]
    public async Task One_rental_returned_many_times_at_the_same_moment_is_completed_exactly_once()
    {
        var motorcycle = (await MotorcyclesAsync(1)).Single();
        var driver = (await DriversAsync(1)).Single();
        var rental = await api.Client.RentAsync(driver, motorcycle);

        // Each request returns on a different day, so each would charge a different amount.
        var answers = await Together.RunAsync(Enumerable.Range(0, Requests).Select(i => (Func<Task<Answer>>)(() =>
            api.Client.PostAsync($"/api/rentals/{rental.Id}/return", new { returnDate = $"2030-06-{18 + i:00}" }))));

        var accepted = answers.Where(a => a.Status == HttpStatusCode.OK).ToList();
        Assert.True(accepted.Count == 1,
            $"{accepted.Count} returns accepted, with final amounts {string.Join(", ", accepted.Select(a => a.Amount("finalAmount")))}. Answers: {Describe(answers)}");
        var stored = await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync());
        Assert.Equal(accepted.Single().Amount("finalAmount"), stored.FinalAmount);
        Assert.All(answers.Where(a => a.Status != HttpStatusCode.OK), a => a.AssertRefused("Rental is not active"));
    }

    [Fact]
    public async Task One_plate_registered_many_times_at_the_same_moment_is_stored_once_and_the_others_are_refused()
    {
        var answers = await Together.RunAsync(Enumerable.Range(0, Requests).Select(i => (Func<Task<Answer>>)(() =>
            api.Client.RegisterMotorcycleAsync(plate: "ABC1D23", identifier: $"MOTO-{i:000}"))));

        Assert.Equal(1, await api.OnDatabaseAsync(db => db.Motorcycles.CountAsync()));
        Assert.True(answers.Count(a => a.IsCreated()) == 1, $"Answers: {Describe(answers)}");
        Assert.All(answers.Where(a => !a.IsCreated()), a => a.AssertRefused("Plate already exists"));
        // The refused ones leave no event behind
        var waiting = await api.OnDatabaseAsync(db => db.OutboxMessages.AsNoTracking().ToListAsync());
        Assert.Contains(answers.Single(a => a.IsCreated()).Id.ToString(), Assert.Single(waiting).Payload);
    }

    [Fact]
    public async Task One_identifier_signed_up_many_times_at_the_same_moment_is_stored_once_and_the_others_are_told_it_exists()
    {
        var answers = await Together.RunAsync(Enumerable.Range(0, Requests).Select(i => (Func<Task<Answer>>)(() =>
            api.Client.SignUpDriverAsync(identifier: "DRV-001", cnpj: $"{10000000000000 + i}", cnhNumber: $"{10000000000 + i}"))));

        Assert.Equal(1, await api.OnDatabaseAsync(db => db.Drivers.CountAsync()));
        Assert.True(answers.Count(a => a.IsCreated()) == 1, $"Answers: {Describe(answers)}");
        Assert.All(answers.Where(a => !a.IsCreated()), a => a.AssertRefused("Identifier already exists"));
    }

    [Theory]
    [InlineData(true, "CNPJ already exists")]
    [InlineData(false, "CNH already exists")]
    public async Task One_company_or_licence_number_signed_up_many_times_at_the_same_moment_is_stored_once(bool sameCompany, string refusal)
    {
        var answers = await Together.RunAsync(Enumerable.Range(0, Requests).Select(i => (Func<Task<Answer>>)(() =>
            api.Client.SignUpDriverAsync(identifier: $"DRV-{i:000}",
                cnpj: sameCompany ? "12345678000195" : $"{10000000000000 + i}",
                cnhNumber: sameCompany ? $"{10000000000 + i}" : "12345678901"))));

        Assert.Equal(1, await api.OnDatabaseAsync(db => db.Drivers.CountAsync()));
        Assert.True(answers.Count(a => a.IsCreated()) == 1, $"Answers: {Describe(answers)}");
        Assert.All(answers.Where(a => !a.IsCreated()), a => a.AssertRefused(refusal));
    }
}
