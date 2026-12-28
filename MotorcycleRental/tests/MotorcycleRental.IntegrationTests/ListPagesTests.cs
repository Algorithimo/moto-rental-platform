using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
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

    private static readonly string[] EveryList = [Motorcycles, Rentals];

    public static TheoryData<string> Lists => new(EveryList);

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static Motorcycle NewMotorcycle(int number) =>
        new($"MOTO-{number:000}", 2024, "Model A", $"AAA{number:0000}", ApiFixture.Today);

    private static Driver NewDriver() =>
        new("DRV-001", "Driver One", "12345678000195", new DateTime(1990, 5, 15), "12345678901", CNHType.A, ApiFixture.Today);

    /// <summary>A driver has one active rental at a time, so each one is returned before the next is created.</summary>
    private static Rental ReturnedRental(Driver driver, Motorcycle motorcycle)
    {
        var rental = Rental.Create(driver, motorcycle, Domain.Enums.RentalPlan.Days7, ApiFixture.Today);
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
            var motorcycles = numbers.Select(NewMotorcycle).ToList();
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
        for (var i = 0; i < stored.Length; i++)
        {
            var id = Guid.Parse(stored[i]);
            var instant = new DateTime(2030, 6, 10 + i, 12, 0, 0, DateTimeKind.Utc);
            await api.OnDatabaseAsync(db => db.Rentals.Where(r => r.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.CreatedAt, instant)));
        }

        var answer = await api.Client.ReadAsync(path);

        Assert.Equal(stored.Reverse(), Keys(Rentals, answer));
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
