using Microsoft.Extensions.Logging.Abstractions;
using MotorcycleRental.Application.DTOs.Driver;
using MotorcycleRental.Application.DTOs.Motorcycle;
using MotorcycleRental.Application.DTOs.Rental;
using MotorcycleRental.Application.Services;
using MotorcycleRental.Application.Validators;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>
/// The clock of these tests is set years away from the real date, so a service that asked the system for the day
/// would fail them.
/// </summary>
public class ServicesUseTheClockTests
{
    private static readonly FixedClock TenthOfJune2030 = FixedClock.On(2030, 6, 10);

    [Fact]
    public async Task The_driver_service_checks_the_age_against_the_clock()
    {
        var unitOfWork = new FakeUnitOfWork();
        var service = new DriverService(unitOfWork, new NoStorage(), new CreateDriverRequestValidator(TenthOfJune2030),
            NullLogger<DriverService>.Instance, TenthOfJune2030);
        var turns18Today = new CreateDriverRequest("DRV-001", "Driver One", "12345678000195", new DateTime(2012, 6, 10), "12345678901", CNHType.A);

        var response = await service.CreateAsync(turns18Today);

        Assert.True(response.Success, string.Join("; ", response.Errors));
        Assert.Single(unitOfWork.Drivers.Items);
    }

    [Fact]
    public async Task The_motorcycle_service_checks_the_year_against_the_clock()
    {
        var unitOfWork = new FakeUnitOfWork();
        var publisher = new RecordingPublisher();
        var service = new MotorcycleService(unitOfWork, publisher, new RunOnce(), new CreateMotorcycleRequestValidator(TenthOfJune2030),
            NullLogger<MotorcycleService>.Instance, TenthOfJune2030);

        var response = await service.CreateAsync(new CreateMotorcycleRequest("MOTO-001", 2031, "Model A", "ABC1D23"));

        Assert.True(response.Success, string.Join("; ", response.Errors));
        Assert.Single(unitOfWork.Motorcycles.Items);
        Assert.Single(publisher.Published);
    }
}
