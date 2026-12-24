using Microsoft.Extensions.Logging.Abstractions;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Application.DTOs.Motorcycle;
using MotorcycleRental.Application.Services;
using MotorcycleRental.Application.Validators;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.Infrastructure.Services;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>
/// The motorcycle service with the real retry: a refusal is answered at once, and only a passing failure is tried
/// again. The waits between attempts are asked of a clock that does not wait.
/// </summary>
public class MotorcycleServiceRetryTests
{
    private static readonly FixedClock TenthOfJune2030 = FixedClock.On(2030, 6, 10);

    private readonly FakeUnitOfWork _unitOfWork = new();

    private MotorcycleService Service(IMessagePublisher publisher) =>
        new(_unitOfWork, publisher, new RetryService(NullLogger<RetryService>.Instance, new InstantDelays()),
            new CreateMotorcycleRequestValidator(TenthOfJune2030), new UpdateMotorcyclePlateRequestValidator(), NullLogger<MotorcycleService>.Instance, TenthOfJune2030);

    [Fact]
    public async Task A_repeated_plate_is_refused_after_one_check()
    {
        _unitOfWork.Motorcycles.Items.Add(new Motorcycle("MOTO-001", 2030, "Model A", "ABC1D23", new DateTime(2030, 6, 10)));

        var response = await Service(new RecordingPublisher()).CreateAsync(new CreateMotorcycleRequest("MOTO-002", 2030, "Model B", "ABC1D23"));

        Assert.False(response.Success);
        Assert.Equal(["Plate already exists"], response.Errors);
        Assert.Equal(1, _unitOfWork.Motorcycles.PlateChecks);
        Assert.Single(_unitOfWork.Motorcycles.Items);
    }

    [Fact]
    public async Task An_invalid_new_plate_is_refused_at_once_with_the_format()
    {
        var motorcycle = new Motorcycle("MOTO-001", 2030, "Model A", "ABC1D23", new DateTime(2030, 6, 10));
        _unitOfWork.Motorcycles.Items.Add(motorcycle);

        var response = await Service(new RecordingPublisher()).UpdatePlateAsync(motorcycle.Id, new UpdateMotorcyclePlateRequest("NOT-A-PLATE"));

        Assert.False(response.Success);
        Assert.Equal([new FieldError("Plate", "Plate must be in format ABC1234 or ABC1D23")], response.FieldErrors);
        Assert.Equal(0, _unitOfWork.Commits);
    }

    [Fact]
    public async Task A_publish_that_fails_once_for_a_passing_reason_is_tried_again_with_the_same_event()
    {
        var publisher = new PublisherThatFailsOnce(new TimeoutException("The broker did not answer in time"));

        var response = await Service(publisher).CreateAsync(new CreateMotorcycleRequest("MOTO-001", 2030, "Model A", "ABC1D23"));

        Assert.True(response.Success, string.Join("; ", response.Errors));
        Assert.Equal(2, publisher.Attempts.Count);
        Assert.Equal(publisher.Attempts[0].Id, publisher.Attempts[1].Id);
    }

    [Fact]
    public async Task A_save_that_fails_once_for_a_passing_reason_starts_clean_and_stores_one_motorcycle()
    {
        _unitOfWork.NextCommitFailsWith = new TimeoutException("The database did not answer in time");

        var response = await Service(new RecordingPublisher()).CreateAsync(new CreateMotorcycleRequest("MOTO-001", 2030, "Model A", "ABC1D23"));

        Assert.True(response.Success, string.Join("; ", response.Errors));
        Assert.Equal(1, _unitOfWork.Commits);
        Assert.Single(_unitOfWork.Motorcycles.Items);
    }

    /// <summary>A publisher whose first attempt fails; it records every event it was handed.</summary>
    private sealed class PublisherThatFailsOnce(Exception failure) : IMessagePublisher
    {
        public List<IDomainEvent> Attempts { get; } = [];

        public Task PublishAsync<T>(T message, string? routingKey = null) where T : IDomainEvent
        {
            Attempts.Add(message);
            return Attempts.Count == 1 ? Task.FromException(failure) : Task.CompletedTask;
        }
    }
}
