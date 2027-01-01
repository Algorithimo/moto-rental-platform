using MotorcycleRental.Application.Notifications;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>Step 2 of the goal with no broker: what happens when the platform hears that a motorcycle was registered.</summary>
public class MotorcycleCreatedHandlerTests : IDisposable
{
    private readonly FakeUnitOfWork _unitOfWork = new();

    public void Dispose() => _unitOfWork.Dispose();

    private MotorcycleCreatedHandler Handler(int cutoffYear = 2024) => new(_unitOfWork, new MotorcycleNotificationSettings(cutoffYear));

    private static MotorcycleCreatedEvent Registered(int year) => new(Guid.NewGuid(), "MOTO-001", year, "Model A", "ABC1D23");

    [Fact]
    public async Task A_motorcycle_of_the_cutoff_year_is_stored_as_one_notification()
    {
        var registered = Registered(year: 2024);

        var outcome = await Handler().HandleAsync(registered);

        Assert.Equal(NotificationOutcome.Stored, outcome);
        var stored = Assert.Single(_unitOfWork.MotorcycleEvents.Items);
        Assert.Equal(registered.MotorcycleId, stored.MotorcycleId);
        Assert.Equal(2024, stored.Year);
        Assert.Equal(registered.Id, stored.SourceEventId);
        Assert.NotNull(stored.ProcessedAt);
        Assert.Contains("ABC1D23", stored.EventData);
        Assert.Equal(1, _unitOfWork.Commits);
    }

    [Theory]
    [InlineData(2023)]
    [InlineData(2025)]
    public async Task A_motorcycle_of_another_year_stores_nothing(int year)
    {
        var outcome = await Handler().HandleAsync(Registered(year));

        Assert.Equal(NotificationOutcome.NotOfTheCutoffYear, outcome);
        Assert.Empty(_unitOfWork.MotorcycleEvents.Items);
        Assert.Equal(0, _unitOfWork.Commits);
    }

    [Fact]
    public async Task The_same_event_delivered_twice_stores_one_notification()
    {
        var registered = Registered(year: 2024);

        var first = await Handler().HandleAsync(registered);
        var second = await Handler().HandleAsync(registered);

        Assert.Equal(NotificationOutcome.Stored, first);
        Assert.Equal(NotificationOutcome.AlreadyHandled, second);
        Assert.Single(_unitOfWork.MotorcycleEvents.Items);
    }

    [Fact]
    public async Task Two_motorcycles_of_the_cutoff_year_are_two_notifications()
    {
        await Handler().HandleAsync(Registered(year: 2024));
        await Handler().HandleAsync(Registered(year: 2024));

        Assert.Equal(2, _unitOfWork.MotorcycleEvents.Items.Count);
    }

    [Fact]
    public async Task The_cutoff_year_is_the_one_of_the_settings()
    {
        var handler = Handler(cutoffYear: 2025);

        Assert.Equal(NotificationOutcome.Stored, await handler.HandleAsync(Registered(year: 2025)));
        Assert.Equal(NotificationOutcome.NotOfTheCutoffYear, await handler.HandleAsync(Registered(year: 2024)));
    }

    [Fact]
    public async Task A_delivery_refused_by_the_database_as_a_duplicate_is_answered_as_already_handled()
    {
        _unitOfWork.NextCommitFailsWith = new BusinessRuleException(MotorcycleCreatedHandler.AlreadyHandledCode, "Event already handled");

        var outcome = await Handler().HandleAsync(Registered(year: 2024));

        Assert.Equal(NotificationOutcome.AlreadyHandled, outcome);
    }

    [Fact]
    public async Task Another_refusal_of_the_database_is_not_hidden()
    {
        _unitOfWork.NextCommitFailsWith = new BusinessRuleException("SOMETHING_ELSE", "Something else");

        await Assert.ThrowsAsync<BusinessRuleException>(() => Handler().HandleAsync(Registered(year: 2024)));
    }
}
