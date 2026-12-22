using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using MotorcycleRental.Application.DTOs.Notification;
using MotorcycleRental.Application.Services;
using MotorcycleRental.Application.Validators;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>What an administrator reads of the notifications stored for step 2 of the goal.</summary>
public class NotificationServiceTests
{
    private static readonly DateTime Noon = new(2030, 6, 10, 12, 0, 0, DateTimeKind.Utc);

    private readonly FakeUnitOfWork _unitOfWork = new();

    private NotificationService Service() =>
        new(_unitOfWork, new ListNotificationsRequestValidator(), NullLogger<NotificationService>.Instance);

    /// <summary>Stores a notification as the handler does, made `minutes` after noon.</summary>
    private MotorcycleEvent Stored(string plate, int minutes, string? eventData = null)
    {
        var created = new MotorcycleCreatedEvent(Guid.NewGuid(), "MOTO-" + plate, 2024, "Model " + plate, plate);
        var notification = new MotorcycleEvent(created.MotorcycleId, EventType.MotorcycleCreated, 2024,
            eventData ?? JsonSerializer.Serialize(created), created.Id) { CreatedAt = Noon.AddMinutes(minutes) };
        _unitOfWork.MotorcycleEvents.Items.Add(notification);
        return notification;
    }

    [Fact]
    public async Task With_nothing_stored_the_list_is_empty_with_a_total_of_zero()
    {
        var response = await Service().ListAsync(new ListNotificationsRequest());

        Assert.True(response.Success);
        Assert.Empty(response.Data!.Items);
        Assert.Equal(0, response.Data.Total);
        Assert.Equal(1, response.Data.Page);
        Assert.Equal(20, response.Data.PageSize);
    }

    [Fact]
    public async Task The_newest_notification_comes_first_with_the_data_kept_in_the_event()
    {
        var older = Stored("OLD1A11", minutes: 0);
        var newer = Stored("NEW2B22", minutes: 5);

        var response = await Service().ListAsync(new ListNotificationsRequest());

        var items = response.Data!.Items.ToList();
        Assert.Equal([newer.Id, older.Id], items.Select(i => i.Id));
        var first = items[0];
        Assert.Equal(newer.MotorcycleId, first.MotorcycleId);
        Assert.Equal(2024, first.Year);
        Assert.Equal(newer.CreatedAt, first.StoredAt);
        Assert.Equal("MOTO-NEW2B22", first.Identifier);
        Assert.Equal("Model NEW2B22", first.Model);
        Assert.Equal("NEW2B22", first.Plate);
    }

    [Fact]
    public async Task A_page_holds_its_size_and_the_total_counts_all_of_them()
    {
        var all = new[] { Stored("AAA1A11", 0), Stored("BBB1A11", 1), Stored("CCC1A11", 2), Stored("DDD1A11", 3), Stored("EEE1A11", 4) };

        var second = await Service().ListAsync(new ListNotificationsRequest(Page: 2, PageSize: 2));

        Assert.Equal([all[2].Id, all[1].Id], second.Data!.Items.Select(i => i.Id));
        Assert.Equal(2, second.Data.Page);
        Assert.Equal(2, second.Data.PageSize);
        Assert.Equal(5, second.Data.Total);
    }

    [Fact]
    public async Task A_page_beyond_the_end_is_an_empty_list_with_the_total()
    {
        Stored("AAA1A11", 0);

        var response = await Service().ListAsync(new ListNotificationsRequest(Page: 3, PageSize: 20));

        Assert.True(response.Success);
        Assert.Empty(response.Data!.Items);
        Assert.Equal(1, response.Data.Total);
    }

    [Fact]
    public async Task A_notification_whose_kept_event_cannot_be_read_is_still_listed_without_the_motorcycle_data()
    {
        var broken = Stored("BRK1A11", 0, eventData: "not json");

        var response = await Service().ListAsync(new ListNotificationsRequest());

        var item = Assert.Single(response.Data!.Items);
        Assert.Equal(broken.Id, item.Id);
        Assert.Equal(broken.MotorcycleId, item.MotorcycleId);
        Assert.Null(item.Identifier);
        Assert.Null(item.Model);
        Assert.Null(item.Plate);
    }

    [Fact]
    public async Task A_refused_paging_answers_with_the_reasons_and_no_data()
    {
        Stored("AAA1A11", 0);

        var response = await Service().ListAsync(new ListNotificationsRequest(Page: 0, PageSize: 500));

        Assert.False(response.Success);
        Assert.Null(response.Data);
        Assert.Equal(["Page must be at least 1", "Page size must be between 1 and 100"], response.Errors);
    }
}
