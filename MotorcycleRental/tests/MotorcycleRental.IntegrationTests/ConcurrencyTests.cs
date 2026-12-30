using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Infrastructure.Data;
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
    private const string AlreadyRegistered = "You are already registered as a driver";

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static string Describe(Answer[] answers) =>
        string.Join(" | ", answers.GroupBy(a => $"{(int)a.Status} {a.Body}").Select(g => $"{g.Count()}x {g.Key}"));

    /// <summary>The client and the id of each driver; the first is person number 1.</summary>
    private async Task<List<(HttpClient Client, Guid Id)>> DriversAsync(int count, WebApplicationFactory<Program>? host = null)
    {
        var drivers = new List<(HttpClient Client, Guid Id)>();
        for (var i = 0; i < count; i++)
        {
            var client = api.Person(i + 1, host);
            drivers.Add((client, (await client.SignUpWithPhotoAsync(cnpj: $"{10000000000000 + i}", cnhNumber: $"{10000000000 + i}")).Id));
        }
        return drivers;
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

        var answers = await Together.RunAsync(drivers.Select(driver => (Func<Task<Answer>>)(() => driver.Client.RentAsync(motorcycle))));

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

        var answers = await Together.RunAsync(motorcycles.Select(motorcycle => (Func<Task<Answer>>)(() => driver.Client.RentAsync(motorcycle))));

        var active = await api.OnDatabaseAsync(db => db.Rentals.CountAsync(r => r.DriverId == driver.Id && r.Status == RentalStatus.Active));
        Assert.True(active == 1, $"{active} active rentals for one driver. Answers: {Describe(answers)}");
        Assert.Equal(1, answers.Count(a => a.IsCreated()));
        Assert.All(answers.Where(a => !a.IsCreated()), a => a.AssertRefused("Driver already has an active rental"));
    }

    [Fact]
    public async Task One_rental_returned_many_times_at_the_same_moment_is_completed_exactly_once()
    {
        var motorcycle = (await MotorcyclesAsync(1)).Single();
        var driver = (await DriversAsync(1)).Single();
        var rental = await driver.Client.RentAsync(motorcycle, "Days15");

        // Each request returns on a different day of the plan, from the 12th of June, so each would charge a different amount.
        var answers = await Together.RunAsync(Enumerable.Range(0, Requests).Select(i => (Func<Task<Answer>>)(() =>
            api.Client.PostAsync($"/api/rentals/{rental.Id}/return", new { returnDate = $"2030-06-{12 + i:00}" }))));

        var accepted = answers.Where(a => a.Status == HttpStatusCode.OK).ToList();
        Assert.True(accepted.Count == 1,
            $"{accepted.Count} returns accepted, with final amounts {string.Join(", ", accepted.Select(a => a.Amount("finalAmount")))}. Answers: {Describe(answers)}");
        var stored = await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync());
        Assert.Equal(accepted.Single().Amount("finalAmount"), stored.FinalAmount);
        Assert.All(answers.Where(a => a.Status != HttpStatusCode.OK), a => a.AssertRefused("Rental is not active"));
        var payment = await api.OnDatabaseAsync(db => db.Payments.AsNoTracking().SingleAsync());
        Assert.Equal((stored.Id, stored.FinalAmount * 100), (payment.RentalId, payment.AmountInCents));
    }

    /// <summary>
    /// The return of the only rental on 14 June (114.00), written with a connection of its own and not committed. With its
    /// payment, as the application stores it, another return waits in the index of the payments; without it, in the row of
    /// the rental, whose version then refuses it.
    /// </summary>
    private Task<HeldTransaction> OfAReturnAsync(bool withPayment) => HeldTransaction.StartAsync(api, async db =>
    {
        var held = await db.Rentals.SingleAsync();
        held.ProcessReturn(new DateTime(2030, 6, 14), ApiFixture.Today);
        if (withPayment) db.Payments.Add(Payment.For(held));
        await db.SaveChangesAsync();
    });

    private async Task<Guid> RentedAsync()
    {
        await DriversAsync(1);
        return (await api.Client.RentAsync((await MotorcyclesAsync(1)).Single())).Id;
    }

    private static Task<Answer> ReturnOnThe18thAsync(HttpClient client, Guid rental) =>
        client.PostAsync($"/api/rentals/{rental}/return", new { returnDate = "2030-06-18" });

    private Task<List<long>> AmountsToChargeAsync() => api.OnDatabaseAsync(db => db.Payments.Select(p => p.AmountInCents).ToListAsync());

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task A_return_that_waits_for_another_answers_as_if_it_had_come_after(bool withPayment, bool firstIsConfirmed)
    {
        var rental = await RentedAsync();
        Task<Answer> second;
        await using (var first = await OfAReturnAsync(withPayment))
        {
            second = ReturnOnThe18thAsync(api.Client, rental);
            await api.UntilWaitingForALockAsync();
            if (firstIsConfirmed) await first.CommitAsync();
        }

        if (firstIsConfirmed) (await second).AssertRefused("Rental is not active");
        else Assert.Equal((HttpStatusCode.OK, 210m), ((await second).Status, (await second).Amount("finalAmount")));
        Assert.Equal(!firstIsConfirmed ? [21000L] : withPayment ? [11400L] : [], await AmountsToChargeAsync());
        await api.AssertNothingLeftOpenAsync();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_return_that_waits_for_one_that_never_ends_stores_nothing_and_can_be_repeated(bool firstIsConfirmed)
    {
        var rental = await RentedAsync();
        await using var host = api.NewHost(b => b.UseSetting("ConnectionStrings:DefaultConnection", api.ConnectionString + ";Command Timeout=1"));
        using var client = host.CreateClient();

        await using (var first = await OfAReturnAsync(withPayment: true))
        {
            (await ReturnOnThe18thAsync(client, rental)).AssertProblem(HttpStatusCode.InternalServerError, "An error occurred while processing your request");
            Assert.Empty(await AmountsToChargeAsync());
            if (firstIsConfirmed) await first.CommitAsync();
        }

        var repeated = await ReturnOnThe18thAsync(client, rental);
        if (firstIsConfirmed) repeated.AssertRefused("Rental is not active");
        else Assert.Equal(HttpStatusCode.OK, repeated.Status);
        Assert.Equal([firstIsConfirmed ? 11400L : 21000L], await AmountsToChargeAsync());
    }

    [Fact]
    public async Task Many_photos_of_one_driver_at_the_same_moment_leave_the_driver_with_one_that_exists()
    {
        var driver = (await DriversAsync(1)).Single();
        // the photo of each request is told from the others by its last byte
        byte[] PhotoOf(int i) => [.. Photos.Png, (byte)i];

        var answers = await Together.RunAsync(Enumerable.Range(0, Requests).Select(i => (Func<Task<Answer>>)(async () =>
        {
            using var form = new MultipartFormDataContent { { new ByteArrayContent(PhotoOf(i)), "file", "cnh.png" } };
            return await Answer.FromAsync(await driver.Client.PostAsync($"/api/drivers/{driver.Id}/cnh-image", form, TestContext.Current.CancellationToken));
        })));

        var accepted = Enumerable.Range(0, Requests).Where(i => answers[i].Status == HttpStatusCode.OK).ToList();
        Assert.True(accepted.Count > 0, Describe(answers));
        Assert.All(answers.Where(a => a.Status != HttpStatusCode.OK), a => a.AssertRefused("The driver was changed or deleted by another request. Read it again and repeat the operation"));
        var reference = (await api.OnDatabaseAsync(db => db.Drivers.AsNoTracking().SingleAsync(d => d.Id == driver.Id))).CNHImageUrl;
        Assert.Contains(reference, await api.PhotosOfAsync(driver.Id));
        var stored = await api.Photos.GetBlobClient(reference).DownloadContentAsync(TestContext.Current.CancellationToken);
        Assert.Contains(stored.Value.Content.ToArray(), accepted.Select(PhotoOf));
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task One_person_signed_up_many_times_at_the_same_moment_is_one_driver(bool sameDocuments)
    {
        var answers = await Together.RunAsync(Enumerable.Range(0, Requests).Select(i => (Func<Task<Answer>>)(() => sameDocuments
            ? api.Client.SignUpDriverAsync()
            : api.Client.SignUpDriverAsync(cnpj: $"{10000000000000 + i}", cnhNumber: $"{10000000000 + i}"))));

        Assert.Equal(1, await api.OnDatabaseAsync(db => db.Drivers.CountAsync()));
        Assert.True(answers.Count(a => a.IsCreated()) == 1, $"Answers: {Describe(answers)}");
        Assert.All(answers.Where(a => !a.IsCreated()), a => a.AssertRefused(AlreadyRegistered));
    }

    /// <summary>The first sign-up was written and not confirmed, and the second, of the same person, waits for it in an index.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_sign_up_that_waits_for_another_of_the_same_person_answers_as_if_it_had_come_after(bool firstIsConfirmed)
    {
        Task<Answer> second;
        await using (var first = await HeldTransaction.StartAsync(api, async db =>
        {
            db.Drivers.Add(new Driver(TestIssuer.Subject, "Driver One", "98765432000110", new DateTime(1990, 5, 15), "10987654321", CNHType.A, ApiFixture.Today));
            await db.SaveChangesAsync();
        }))
        {
            second = api.Client.SignUpDriverAsync();
            await api.UntilWaitingForALockAsync();
            if (firstIsConfirmed) await first.CommitAsync();
        }

        if (firstIsConfirmed) (await second).AssertRefused(AlreadyRegistered);
        else (await second).AssertCreated();
        var stored = await api.OnDatabaseAsync(db => db.Drivers.AsNoTracking().SingleAsync());
        Assert.Equal(firstIsConfirmed ? "98765432000110" : "12345678000195", stored.CNPJ.Value);
    }

    [Theory]
    [InlineData(true, "CNPJ already exists")]
    [InlineData(false, "CNH already exists")]
    public async Task One_company_or_licence_number_signed_up_many_times_at_the_same_moment_is_stored_once(bool sameCompany, string refusal)
    {
        var answers = await Together.RunAsync(Enumerable.Range(0, Requests).Select(i => (Func<Task<Answer>>)(() =>
            api.Person(i + 1).SignUpDriverAsync(cnpj: sameCompany ? "12345678000195" : $"{10000000000000 + i}",
                cnhNumber: sameCompany ? $"{10000000000 + i}" : "12345678901"))));

        Assert.Equal(1, await api.OnDatabaseAsync(db => db.Drivers.CountAsync()));
        Assert.True(answers.Count(a => a.IsCreated()) == 1, $"Answers: {Describe(answers)}");
        Assert.All(answers.Where(a => !a.IsCreated()), a => a.AssertRefused(refusal));
    }

    // "Both done" is a valid order (the plate first, then the rental), so counting the answers proves little: a change
    // of plate that was done must have begun its commit before the rental was in the database (#188). Which order each
    // round gets is luck; the orders themselves are forced in PlateChangeRaceTests.
    [Fact]
    public async Task A_change_of_plate_and_a_rental_sent_together_many_times_end_as_one_after_the_other()
    {
        const int rounds = 30;
        var motorcycles = await MotorcyclesAsync(rounds);
        var order = new OrderOfTheSaves();
        await using var host = HostWith(order);
        using var client = host.CreateClient();
        var drivers = await DriversAsync(rounds, host);

        for (var i = 0; i < rounds; i++)
        {
            order.Clear();
            var (motorcycle, driver, plate) = (motorcycles[i], drivers[i], $"DEF4G{i:00}");

            var answers = await Together.RunAsync<Answer>([() => ChangePlateAsync(client, motorcycle, plate), () => driver.Client.RentAsync(motorcycle)]);

            answers[1].AssertCreated();
            await AssertThePlateAgreesAsync(answers[0], motorcycle, plate, order);
        }

        await api.AssertNothingLeftOpenAsync();
    }

    [Fact]
    public async Task A_change_of_plate_a_rental_and_a_delete_sent_together_many_times_end_as_one_after_the_other()
    {
        const int rounds = 30;
        var motorcycles = await MotorcyclesAsync(rounds);
        var order = new OrderOfTheSaves();
        await using var host = HostWith(order);
        using var client = host.CreateClient();
        var drivers = await DriversAsync(rounds, host);

        for (var i = 0; i < rounds; i++)
        {
            order.Clear();
            var (motorcycle, driver, plate) = (motorcycles[i], drivers[i], $"DEF4G{i:00}");

            var answers = await Together.RunAsync<Answer>([() => ChangePlateAsync(client, motorcycle, plate), () => driver.Client.RentAsync(motorcycle),
                async () => await Answer.FromAsync(await client.DeleteAsync($"/api/admin/motorcycles/{motorcycle}", TestContext.Current.CancellationToken))]);
            var (change, rental, delete) = (answers[0], answers[1], answers[2]);

            if (rental.IsCreated())
            {
                delete.AssertRefused("Motorcycle cannot be deleted because it has rental records");
                await AssertThePlateAgreesAsync(change, motorcycle, plate, order);
            }
            else
            {
                rental.AssertNotFound("Motorcycle not found");
                Assert.True(delete.Status == HttpStatusCode.OK, delete.ToString());
                if (change.Status != HttpStatusCode.OK) change.AssertNotFound("Motorcycle not found");
                Assert.False(await api.OnDatabaseAsync(db => db.Motorcycles.AnyAsync(m => m.Id == motorcycle)));
            }
        }

        await api.AssertNothingLeftOpenAsync();
    }

    private const string NoPhoto = "The photo of your driving licence was not received. Send it before renting";

    /// <summary>The photo of the only driver, written as the repository saves it and not committed yet.</summary>
    private Task<HeldTransaction> OfAPhotoAsync(string name) => HeldTransaction.StartAsync(api, async db =>
    {
        var driver = await db.Drivers.SingleAsync();
        driver.UpdateCNHImage(name);
        db.Drivers.Update(driver);
        await db.SaveChangesAsync();
    });

    // shorter than the three seconds a request waits for a lock: a rental that waited would not be in time
    private static Task<Answer> WithoutWaitingAsync(Task<Answer> renting) =>
        renting.WaitAsync(TimeSpan.FromSeconds(2.5), TestContext.Current.CancellationToken);

    [Fact]
    public async Task A_rental_asked_while_the_first_photo_is_being_saved_is_refused_and_accepted_afterwards()
    {
        var motorcycle = (await MotorcyclesAsync(1)).Single();
        (await api.Client.SignUpDriverAsync()).AssertCreated();
        // the first requests of the host take longer than a lock would
        await api.Client.ReadAsync("/api/motorcycles/available");

        await using (var photo = await OfAPhotoAsync("cnh/photo.png"))
        {
            (await WithoutWaitingAsync(api.Client.RentAsync(motorcycle))).AssertRefused(NoPhoto);
            await photo.CommitAsync();
        }

        Assert.Equal(0, await api.OnDatabaseAsync(db => db.Rentals.CountAsync()));
        (await api.Client.RentAsync(motorcycle)).AssertCreated();
    }

    [Fact]
    public async Task A_rental_does_not_wait_for_a_photo_being_replaced()
    {
        var motorcycle = (await MotorcyclesAsync(1)).Single();
        (await api.Client.SignUpWithPhotoAsync()).AssertCreated();

        await using (var photo = await OfAPhotoAsync("cnh/another.png"))
        {
            (await WithoutWaitingAsync(api.Client.RentAsync(motorcycle))).AssertCreated();
            await photo.CommitAsync();
        }

        Assert.Equal("cnh/another.png", (await api.OnDatabaseAsync(db => db.Drivers.AsNoTracking().SingleAsync())).CNHImageUrl);
        Assert.Equal(1, await api.OnDatabaseAsync(db => db.Rentals.CountAsync()));
        await api.AssertNothingLeftOpenAsync();
    }

    [Fact]
    public async Task Requests_together_with_no_photo_are_all_refused()
    {
        var motorcycles = await MotorcyclesAsync(Requests);
        (await api.Client.SignUpDriverAsync()).AssertCreated();

        var answers = await Together.RunAsync(motorcycles.Select(motorcycle => (Func<Task<Answer>>)(() => api.Client.RentAsync(motorcycle))));

        Assert.All(answers, a => a.AssertRefused(NoPhoto));
        Assert.Equal(0, await api.OnDatabaseAsync(db => db.Rentals.CountAsync()));
    }

    private WebApplicationFactory<Program> HostWith(OrderOfTheSaves order) => api.NewHost(b => b.ConfigureTestServices(services =>
        services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(order.Interceptors))));

    private static async Task<Answer> ChangePlateAsync(HttpClient client, Guid motorcycle, string plate) => await Answer.FromAsync(
        await client.PutAsJsonAsync($"/api/admin/motorcycles/{motorcycle}/plate", new { plate }, TestContext.Current.CancellationToken));

    /// <summary>The motorcycle is rented: its plate changed before the rental, or the change was refused as in sequence.</summary>
    private async Task AssertThePlateAgreesAsync(Answer change, Guid motorcycle, string plate, OrderOfTheSaves order)
    {
        var stored = await api.OnDatabaseAsync(db => db.Motorcycles.AsNoTracking().SingleAsync(m => m.Id == motorcycle));
        var rental = await api.OnDatabaseAsync(db => db.Rentals.AsNoTracking().SingleAsync(r => r.MotorcycleId == motorcycle));
        Assert.Equal(RentalStatus.Active, rental.Status);
        Assert.Equal(change.Status == HttpStatusCode.OK, stored.Plate.Value == plate);
        if (change.Status == HttpStatusCode.OK)
        {
            Assert.True(order.ChangeBeganItsCommit < order.RentalWasInserted,
                $"The change of plate began its commit at {order.ChangeBeganItsCommit}, after the rental was inserted at {order.RentalWasInserted}");
        }
        else
        {
            change.AssertRefused("Cannot update plate while motorcycle has active rentals");
        }
    }
}
