using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.Application.Notifications;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>What an administrator reads of the stored notifications, with no broker: they are stored through the handler.</summary>
[Collection(ApiCollection.Name)]
public class NotificationListingTests(ApiFixture api) : IAsyncLifetime
{
    private const string Path = "/api/admin/notifications";

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>Stores one notification of the cutoff year through the handler, as the worker does.</summary>
    private async Task<MotorcycleCreatedEvent> StoreAsync(string plate)
    {
        var created = new MotorcycleCreatedEvent(Guid.NewGuid(), "MOTO-" + plate, 2024, "Model " + plate, plate);
        await using var scope = api.OnHost(services => services.CreateAsyncScope());
        var outcome = await scope.ServiceProvider.GetRequiredService<IMotorcycleCreatedHandler>().HandleAsync(created);
        Assert.Equal(NotificationOutcome.Stored, outcome);
        return created;
    }

    private static Guid[] MotorcycleIds(Answer answer) =>
        answer.Data.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("motorcycleId").GetGuid()).ToArray();

    private static int Number(Answer answer, string name) => answer.Data.GetProperty(name).GetInt32();

    [Fact]
    public async Task With_nothing_stored_the_list_is_empty_with_the_default_paging()
    {
        var answer = await api.Client.ReadAsync(Path);

        Assert.Equal(HttpStatusCode.OK, answer.Status);
        Assert.Empty(answer.Data.GetProperty("items").EnumerateArray());
        Assert.Equal(1, Number(answer, "page"));
        Assert.Equal(20, Number(answer, "pageSize"));
        Assert.Equal(0, Number(answer, "total"));
    }

    [Fact]
    public async Task The_newest_notification_comes_first_with_the_motorcycle_data_kept_in_the_event()
    {
        var first = await StoreAsync("AAA1A11");
        var second = await StoreAsync("BBB2B22");
        var third = await StoreAsync("CCC3C33");

        var answer = await api.Client.ReadAsync(Path);

        Assert.Equal(HttpStatusCode.OK, answer.Status);
        Assert.Equal([third.MotorcycleId, second.MotorcycleId, first.MotorcycleId], MotorcycleIds(answer));
        Assert.Equal(3, Number(answer, "total"));
        var newest = answer.Data.GetProperty("items")[0];
        Assert.Equal(2024, newest.GetProperty("year").GetInt32());
        Assert.Equal("MOTO-CCC3C33", newest.GetProperty("identifier").GetString());
        Assert.Equal("Model CCC3C33", newest.GetProperty("model").GetString());
        Assert.Equal("CCC3C33", newest.GetProperty("plate").GetString());
        var stored = await api.OnDatabaseAsync(db => Task.FromResult(db.MotorcycleEvents.Single(e => e.MotorcycleId == third.MotorcycleId)));
        Assert.Equal(stored.Id, newest.GetProperty("id").GetGuid());
        Assert.Equal(stored.CreatedAt, newest.GetProperty("storedAt").GetDateTime(), TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task Five_notifications_are_read_in_two_pages_with_the_same_total()
    {
        var stored = new List<MotorcycleCreatedEvent>();
        foreach (var plate in new[] { "AAA1A11", "BBB2B22", "CCC3C33", "DDD4D44", "EEE5E55" }) stored.Add(await StoreAsync(plate));
        Guid[] newestFirst = [.. stored.AsEnumerable().Reverse().Select(e => e.MotorcycleId)];

        var firstPage = await api.Client.ReadAsync(Path + "?page=1&pageSize=3");
        var secondPage = await api.Client.ReadAsync(Path + "?page=2&pageSize=3");

        Assert.Equal(newestFirst[..3], MotorcycleIds(firstPage));
        Assert.Equal(newestFirst[3..], MotorcycleIds(secondPage));
        Assert.Equal((1, 3, 5), (Number(firstPage, "page"), Number(firstPage, "pageSize"), Number(firstPage, "total")));
        Assert.Equal((2, 3, 5), (Number(secondPage, "page"), Number(secondPage, "pageSize"), Number(secondPage, "total")));
    }

    [Theory]
    [InlineData("?page=2&pageSize=20")]
    [InlineData("?page=2147483647&pageSize=100")]
    public async Task A_page_beyond_the_end_is_an_empty_list_with_the_total(string query)
    {
        await StoreAsync("AAA1A11");
        await StoreAsync("BBB2B22");

        var answer = await api.Client.ReadAsync(Path + query);

        Assert.Equal(HttpStatusCode.OK, answer.Status);
        Assert.Empty(MotorcycleIds(answer));
        Assert.Equal(2, Number(answer, "total"));
    }

    [Theory]
    [InlineData("?page=0", "Page must be at least 1")]
    [InlineData("?page=-1", "Page must be at least 1")]
    [InlineData("?pageSize=0", "Page size must be between 1 and 100")]
    [InlineData("?pageSize=-5", "Page size must be between 1 and 100")]
    [InlineData("?pageSize=101", "Page size must be between 1 and 100")]
    public async Task A_page_or_a_size_out_of_range_is_refused_with_the_envelope_of_the_other_validations(string query, string error)
    {
        await StoreAsync("AAA1A11");

        var answer = await api.Client.ReadAsync(Path + query);

        Assert.Equal(HttpStatusCode.BadRequest, answer.Status);
        Assert.False(answer.Body.GetProperty("success").GetBoolean());
        Assert.Equal([error], answer.Errors);
    }

    [Fact]
    public async Task The_largest_size_allowed_is_accepted()
    {
        var answer = await api.Client.ReadAsync(Path + "?pageSize=100");

        Assert.Equal(HttpStatusCode.OK, answer.Status);
        Assert.Equal(100, Number(answer, "pageSize"));
    }
}
