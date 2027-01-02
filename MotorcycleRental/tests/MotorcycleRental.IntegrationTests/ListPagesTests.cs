using System.Data.Common;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// The pages of the three lists: the motorcycles, the available ones and the rentals of a driver (#207). One set of
/// scenarios, the ones of the notifications (#20), runs against each list.
/// </summary>
[Collection(ApiCollection.Name)]
public class ListPagesTests(ApiFixture api) : IAsyncLifetime
{
    public const string Motorcycles = "motorcycles";
    public const string Available = "available";
    public const string Rentals = "rentals";

    public static TheoryData<string> Lists => new(Motorcycles, Available, Rentals);

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static Motorcycle NewMotorcycle(int number, string model = "Model A") =>
        new($"MOTO-{number:000}", 2024, model, $"AAA{number:0000}", ApiFixture.Today);

    private static Driver NewDriver() => WithPhoto(
        new(TestIssuer.Person(1), "Driver One", "12345678000195", new DateTime(1990, 5, 15), "12345678901", CNHType.A, ApiFixture.Today));

    private static Driver SecondDriver() => WithPhoto(
        new(TestIssuer.Person(2), "Driver Two", "11222333000181", new DateTime(1990, 5, 15), "98765432100", CNHType.A, ApiFixture.Today));

    private static Driver WithPhoto(Driver driver)
    {
        driver.UpdateCNHImage("cnh/photo.png");
        return driver;
    }

    /// <summary>A driver has one active rental at a time, so each one is returned before the next is created.</summary>
    private static Rental ReturnedRental(Driver driver, Motorcycle motorcycle)
    {
        var rental = Rental.Create(driver, motorcycle, RentalPlan.Days7, ApiFixture.Today);
        rental.ProcessReturn(ApiFixture.Today.AddDays(8), ApiFixture.Today);
        return rental;
    }

    /// <summary>
    /// Stores the rows of one list, one by one and in this order of their numbers. Answers the address of the list and
    /// what tells each row apart in the answer, in the order in which they were stored.
    /// </summary>
    private async Task<(string Path, string[] Keys)> StoreAsync(string list, params int[] numbers)
    {
        if (list != Rentals)
        {
            var motorcycles = numbers.Select(number => NewMotorcycle(number)).ToList();
            await api.OnDatabaseAsync(async db =>
            {
                foreach (var motorcycle in motorcycles)
                {
                    db.Motorcycles.Add(motorcycle);
                    await db.SaveChangesAsync();
                }
            });
            var path = list == Motorcycles ? "/api/admin/motorcycles" : "/api/motorcycles/available";
            return (path, [.. motorcycles.Select(m => m.Plate.Value)]);
        }

        var driver = NewDriver();
        var rented = NewMotorcycle(1);
        var rentals = numbers.Select(_ => ReturnedRental(driver, rented)).ToList();
        await api.OnDatabaseAsync(async db =>
        {
            db.AddRange(driver, rented);
            db.Rentals.AddRange(rentals);
            await db.SaveChangesAsync();
        });
        return ($"/api/rentals/driver/{driver.Id}", [.. rentals.Select(r => r.Id.ToString())]);
    }

    private static int[] UpTo(int count) => [.. Enumerable.Range(1, count)];

    private static string[] Keys(string list, Answer answer) =>
        [.. answer.Data.GetProperty("items").EnumerateArray()
            .Select(row => row.GetProperty(list == Rentals ? "id" : "plate").GetString()!)];

    private static int Number(Answer answer, string name) => answer.Data.GetProperty(name).GetInt32();

    [Theory]
    [MemberData(nameof(Lists))]
    public async Task A_list_with_more_rows_than_the_largest_page_answers_one_page(string list)
    {
        var (path, _) = await StoreAsync(list, UpTo(101));

        var answer = await api.Client.ReadAsync(path + "?page=1&pageSize=100");

        Assert.Equal(HttpStatusCode.OK, answer.Status);
        // In whatever form the answer has, so that this fails by the number of rows and not by a missing name
        var rows = answer.Data.ValueKind == JsonValueKind.Array
            ? answer.Data
            : answer.Data.EnumerateObject().Single(p => p.Value.ValueKind == JsonValueKind.Array).Value;
        Assert.Equal(100, rows.GetArrayLength());
    }

    [Theory]
    [MemberData(nameof(Lists))]
    public async Task With_no_parameters_the_first_page_has_the_default_size_and_the_total(string list)
    {
        var (path, _) = await StoreAsync(list, UpTo(101));

        var answer = await api.Client.ReadAsync(path);

        Assert.Equal(HttpStatusCode.OK, answer.Status);
        Assert.Equal(20, Keys(list, answer).Length);
        Assert.Equal((1, 20, 101), (Number(answer, "page"), Number(answer, "pageSize"), Number(answer, "total")));
    }

    [Theory]
    [MemberData(nameof(Lists))]
    public async Task With_nothing_stored_the_list_is_empty_with_a_total_of_zero(string list)
    {
        var (path, _) = await StoreAsync(list);

        var answer = await api.Client.ReadAsync(path);

        Assert.Equal(HttpStatusCode.OK, answer.Status);
        Assert.Empty(Keys(list, answer));
        Assert.Equal((1, 20, 0), (Number(answer, "page"), Number(answer, "pageSize"), Number(answer, "total")));
    }

    [Theory]
    [MemberData(nameof(Lists))]
    public async Task A_page_beyond_the_end_is_an_empty_list_with_the_total(string list)
    {
        var (path, _) = await StoreAsync(list, 1, 2);

        foreach (var query in new[] { "?page=2&pageSize=20", "?page=2147483647&pageSize=100" })
        {
            var answer = await api.Client.ReadAsync(path + query);

            Assert.Equal(HttpStatusCode.OK, answer.Status);
            Assert.Empty(Keys(list, answer));
            Assert.Equal(2, Number(answer, "total"));
        }
    }

    [Theory]
    [MemberData(nameof(Lists))]
    public async Task A_page_or_a_size_out_of_range_is_refused_with_the_sentences_of_the_notifications(string list)
    {
        const string Page = "Page must be at least 1";
        const string Size = "Page size must be between 1 and 100";
        var (path, _) = await StoreAsync(list, 1);

        (await api.Client.ReadAsync(path + "?page=0")).AssertInvalid("page", Page);
        (await api.Client.ReadAsync(path + "?page=-1")).AssertInvalid("page", Page);
        (await api.Client.ReadAsync(path + "?pageSize=0")).AssertInvalid("pageSize", Size);
        (await api.Client.ReadAsync(path + "?pageSize=-5")).AssertInvalid("pageSize", Size);
        (await api.Client.ReadAsync(path + "?pageSize=101")).AssertInvalid("pageSize", Size);
        (await api.Client.ReadAsync(path + "?page=0&pageSize=101")).AssertInvalid(("page", Page), ("pageSize", Size));
    }

    [Theory]
    [MemberData(nameof(Lists))]
    public async Task Walking_the_pages_returns_every_row_once_in_the_order_of_the_list(string list)
    {
        // Rows that tie: motorcycles of one model, rentals created at one instant
        var (path, stored) = await StoreAsync(list, 3, 1, 5, 2, 4);
        if (list == Rentals)
        {
            var instant = new DateTime(2030, 6, 10, 12, 0, 0, DateTimeKind.Utc);
            await api.OnDatabaseAsync(db => db.Rentals.ExecuteUpdateAsync(s => s.SetProperty(r => r.CreatedAt, instant)));
        }
        // By plate, which is unique; the rentals of one instant by id, the largest first
        string[] expected = list == Rentals
            ? [.. stored.OrderDescending(StringComparer.Ordinal)]
            : [.. stored.Order(StringComparer.Ordinal)];

        var pages = new List<string[]>();
        foreach (var page in new[] { 1, 2, 3 })
        {
            var answer = await api.Client.ReadAsync($"{path}?page={page}&pageSize=2");
            Assert.Equal((page, 2, 5), (Number(answer, "page"), Number(answer, "pageSize"), Number(answer, "total")));
            pages.Add(Keys(list, answer));
        }

        Assert.Equal([2, 2, 1], pages.Select(p => p.Length));
        Assert.Equal(expected, pages.SelectMany(p => p));
    }

    [Fact]
    public async Task The_rentals_of_a_driver_come_newest_first()
    {
        var (path, stored) = await StoreAsync(Rentals, 1, 2, 3);
        await CreatedOneDayApartAsync(stored.Select(Guid.Parse));

        var answer = await api.Client.ReadAsync(path);

        Assert.Equal(stored.Reverse(), Keys(Rentals, answer));
    }

    /// <summary>The rentals, from the oldest to the newest.</summary>
    private async Task CreatedOneDayApartAsync(IEnumerable<Guid> rentals)
    {
        var instant = new DateTime(2030, 6, 10, 12, 0, 0, DateTimeKind.Utc);
        foreach (var id in rentals)
        {
            await api.OnDatabaseAsync(db => db.Rentals.Where(r => r.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.CreatedAt, instant)));
            instant = instant.AddDays(1);
        }
    }

    [Fact]
    public async Task The_rentals_of_a_driver_come_newest_first_with_the_status_of_each()
    {
        var driver = NewDriver();
        var motorcycle = NewMotorcycle(1);
        Rental[] rentals = [ReturnedRental(driver, motorcycle), ReturnedRental(driver, motorcycle), Rental.Create(driver, motorcycle, RentalPlan.Days7, ApiFixture.Today)];
        await api.OnDatabaseAsync(async db =>
        {
            db.AddRange(driver, motorcycle);
            await db.SaveChangesAsync();
        });
        await CreatedOneDayApartAsync(rentals.Select(r => r.Id));

        var answer = await api.Client.ReadAsync($"/api/rentals/driver/{driver.Id}");

        Assert.Equal(
            [(rentals[2].Id, "Active"), (rentals[1].Id, "Completed"), (rentals[0].Id, "Completed")],
            answer.Data.GetProperty("items").EnumerateArray().Select(r => (r.GetProperty("id").GetGuid(), r.GetProperty("status").GetString()!)));
        Assert.Equal(3, Number(answer, "total"));
    }

    [Fact]
    public async Task Each_rental_of_the_list_has_the_model_and_the_plate_of_its_own_motorcycle()
    {
        var driver = NewDriver();
        Motorcycle first = NewMotorcycle(1, "Model A"), second = NewMotorcycle(2, "Model B");
        var returned = ReturnedRental(driver, first);
        var active = Rental.Create(driver, second, RentalPlan.Days7, ApiFixture.Today);
        await api.OnDatabaseAsync(async db =>
        {
            db.AddRange(driver, first, second);
            await db.SaveChangesAsync();
        });

        var answer = await api.Client.ReadAsync($"/api/rentals/driver/{driver.Id}");

        Assert.Equal(
            [(active.Id, "Model B", "AAA0002"), (returned.Id, "Model A", "AAA0001")],
            answer.Data.GetProperty("items").EnumerateArray()
                .Select(r => (r.GetProperty("id").GetGuid(), r.GetProperty("motorcycleModel").GetString()!, r.GetProperty("motorcyclePlate").GetString()!))
                .OrderByDescending(r => r.Item2));
    }

    [Fact]
    public async Task The_motorcycles_come_by_plate_and_a_rented_one_is_among_them()
    {
        var (path, plates) = await StoreAsync(Motorcycles, 3, 1, 5, 2, 4);
        await RentAsync(NewDriver(), plates[3]);

        var answer = await api.Client.ReadAsync(path);

        Assert.Equal(["AAA0001", "AAA0002", "AAA0003", "AAA0004", "AAA0005"], Keys(Motorcycles, answer));
        Assert.Equal(5, Number(answer, "total"));
    }

    [Fact]
    public async Task The_available_motorcycles_come_by_model_and_then_by_plate()
    {
        await api.OnDatabaseAsync(async db =>
        {
            db.Motorcycles.AddRange(NewMotorcycle(1, "Model B"), NewMotorcycle(6), NewMotorcycle(4, "Model B"), NewMotorcycle(2), NewMotorcycle(3), NewMotorcycle(5, "Model B"));
            await db.SaveChangesAsync();
        });
        await RentAsync(NewDriver(), "AAA0003");
        await RentAsync(SecondDriver(), "AAA0004");

        var answer = await api.Client.ReadAsync("/api/motorcycles/available");

        Assert.Equal(["AAA0002", "AAA0006", "AAA0001", "AAA0005"], Keys(Available, answer));
        Assert.Equal(4, Number(answer, "total"));
    }

    [Fact]
    public async Task A_rented_motorcycle_is_in_no_page_of_the_available_ones()
    {
        var (path, plates) = await StoreAsync(Available, 1, 2, 3, 4, 5);
        var second = await RentAsync(NewDriver(), plates[1]);
        await RentAsync(SecondDriver(), plates[3]);

        var first = await api.Client.ReadAsync(path + "?page=1&pageSize=2");
        var last = await api.Client.ReadAsync(path + "?page=2&pageSize=2");

        Assert.Equal((3, 3), (Number(first, "total"), Number(last, "total")));
        Assert.Equal([plates[0], plates[2], plates[4]], Keys(Available, first).Concat(Keys(Available, last)));

        await api.OnDatabaseAsync(async db =>
        {
            var rental = await db.Rentals.SingleAsync(r => r.Id == second);
            rental.ProcessReturn(ApiFixture.Today.AddDays(8), ApiFixture.Today);
            await db.SaveChangesAsync();
        });
        var after = await api.Client.ReadAsync(path);

        Assert.Equal([plates[0], plates[1], plates[2], plates[4]], Keys(Available, after));
    }

    [Fact]
    public async Task A_motorcycle_rented_between_the_count_and_the_page_is_not_listed()
    {
        var (path, plates) = await StoreAsync(Available, 1, 2, 3);
        var otherRequest = new AnotherRequestBeforeThePage(() => RentAsync(NewDriver(), plates[1]));
        await using var host = api.NewHost(b => b.ConfigureTestServices(services =>
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(otherRequest))));
        using var client = host.CreateClient();

        var answer = await client.ReadAsync(path);

        Assert.True(otherRequest.Played);
        Assert.Equal(HttpStatusCode.OK, answer.Status);
        Assert.Equal([plates[0], plates[2]], Keys(Available, answer));
        Assert.Equal(3, Number(answer, "total"));
        Assert.Equal(2, Number(await client.ReadAsync(path), "total"));
    }

    /// <summary>Rents a stored motorcycle to a new driver, with a connection of its own. Answers the id of the rental.</summary>
    private async Task<Guid> RentAsync(Driver driver, string plate)
    {
        var id = Guid.Empty;
        await api.OnDatabaseAsync(async db =>
        {
            var motorcycle = await db.Motorcycles.SingleAsync(m => m.Plate.Value == plate);
            var rental = Rental.Create(driver, motorcycle, RentalPlan.Days7, ApiFixture.Today);
            db.Add(driver);
            db.Rentals.Add(rental);
            await db.SaveChangesAsync();
            id = rental.Id;
        });
        return id;
    }

    /// <summary>Does the work of another request just before the first statement of the host that cuts a page.</summary>
    private sealed class AnotherRequestBeforeThePage(Func<Task> work) : DbCommandInterceptor
    {
        public bool Played { get; private set; }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (!Played && command.CommandText.Contains("LIMIT", StringComparison.Ordinal))
            {
                Played = true;
                await work();
            }

            return result;
        }
    }

    [Theory]
    [MemberData(nameof(Lists))]
    public async Task Each_list_makes_these_trips_and_none_reads_rows_without_a_limit(string list)
    {
        var (path, _) = await StoreAsync(list, 1, 2);
        var trips = new DatabaseTrips();
        await using var host = api.NewHost(b => b.ConfigureTestServices(services =>
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(trips.Interceptors))));
        using var client = host.CreateClient();

        Assert.Equal(2, Keys(list, await client.ReadAsync(path)).Length);

        // The count and the page: a third trip would be a read of its own, such as the ids of the rented motorcycles.
        // The rentals have one before them: whose they are decides who may read them (#29)
        var made = trips.Take();
        Assert.True(made.Count == (list == Rentals ? 3 : 2), $"Expected the count and the page, and the driver of the rentals, made: {string.Join(" | ", made)}");
        if (list == Rentals) Assert.Equal("SELECT Drivers", made[0]);
        Assert.All(trips.Statements, sql => Assert.True(
            sql.Contains("count(*)", StringComparison.OrdinalIgnoreCase) || sql.Contains("LIMIT", StringComparison.Ordinal),
            $"A statement that reads rows with no limit: {sql}"));
    }

    [Fact]
    public async Task The_filter_by_plate_works_with_pages_and_its_total_counts_what_it_found()
    {
        await api.Client.RegisterMotorcycleAsync(plate: "ABC1D23", identifier: "MOTO-001");
        await api.Client.RegisterMotorcycleAsync(plate: "XYZ9K87", identifier: "MOTO-002");
        await api.Client.RegisterMotorcycleAsync(plate: "ABC1D21", identifier: "MOTO-003");
        await api.Client.RegisterMotorcycleAsync(plate: "ABC1D22", identifier: "MOTO-004");

        var answer = await api.Client.ReadAsync("/api/admin/motorcycles?plate=abc&page=2&pageSize=2");

        Assert.Equal(["ABC1D23"], Keys(Motorcycles, answer));
        Assert.Equal((2, 2, 3), (Number(answer, "page"), Number(answer, "pageSize"), Number(answer, "total")));

        var none = await api.Client.ReadAsync("/api/admin/motorcycles?plate=QQQ");
        Assert.Equal(HttpStatusCode.OK, none.Status);
        Assert.Empty(Keys(Motorcycles, none));
        Assert.Equal(0, Number(none, "total"));
    }

    [Fact]
    public async Task A_plate_that_is_not_accepted_and_a_wrong_page_are_told_together()
    {
        var answer = await api.Client.ReadAsync("/api/admin/motorcycles?plate=%00&page=0");

        answer.AssertInvalid(
            ("plate", "Plate has a character that is not accepted: the null character (U+0000)"),
            ("page", "Page must be at least 1"));
    }
}
