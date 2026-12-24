using Microsoft.Extensions.Logging.Abstractions;
using MotorcycleRental.Application.DTOs.Driver;
using MotorcycleRental.Application.DTOs.Motorcycle;
using MotorcycleRental.Application.Services;
using MotorcycleRental.Application.Validators;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>What a service answers when it says no, and what it does when it cannot do the work (#163).</summary>
public class ErrorKindTests
{
    private static readonly FixedClock TenthOfJune2030 = FixedClock.On(2030, 6, 10);

    private readonly FakeUnitOfWork _unitOfWork = new();

    private DriverService Drivers() => new(_unitOfWork, new RecordingStorage(), new CreateDriverRequestValidator(TenthOfJune2030),
        NullLogger<DriverService>.Instance, TenthOfJune2030);

    private MotorcycleService Motorcycles() => new(_unitOfWork, new RecordingPublisher(), new RunOnce(),
        new CreateMotorcycleRequestValidator(TenthOfJune2030), NullLogger<MotorcycleService>.Instance, TenthOfJune2030);

    private Driver StoredDriver(CNHType category = CNHType.A)
    {
        var driver = new Driver("DRV-001", "Driver One", "12345678000195", new DateTime(1990, 5, 15), "12345678901", category, new DateTime(2030, 6, 10));
        _unitOfWork.Drivers.Items.Add(driver);
        return driver;
    }

    private Motorcycle StoredMotorcycle(string plate = "ABC1D23")
    {
        var motorcycle = new Motorcycle("MOTO-001", 2030, "Model A", plate, new DateTime(2030, 6, 10));
        _unitOfWork.Motorcycles.Items.Add(motorcycle);
        return motorcycle;
    }

    private static UpdateDriverCNHImageRequest Photo(string fileName = "cnh.png") =>
        new() { ImageStream = new MemoryStream([1, 2, 3]), FileName = fileName, ContentType = "image/png" };

    [Fact]
    public async Task A_record_changed_by_another_request_is_a_refusal_with_the_message_of_the_operation()
    {
        var driver = StoredDriver();
        var motorcycle = StoredMotorcycle();
        var conflict = new ConcurrencyConflictException("The record was changed by another request");

        _unitOfWork.NextCommitFailsWith = conflict;
        var photo = await Drivers().UpdateCNHImageAsync(driver.Id, Photo());
        _unitOfWork.NextCommitFailsWith = conflict;
        var plate = await Motorcycles().UpdatePlateAsync(motorcycle.Id, new UpdateMotorcyclePlateRequest("XYZ9876"));
        _unitOfWork.NextCommitFailsWith = conflict;
        var delete = await Motorcycles().DeleteAsync(motorcycle.Id);

        Assert.Equal(["An error occurred while updating the CNH image"], photo.Errors);
        Assert.Equal(["An error occurred while updating the plate"], plate.Errors);
        Assert.Equal(["An error occurred while deleting the motorcycle"], delete.Errors);
    }
}
