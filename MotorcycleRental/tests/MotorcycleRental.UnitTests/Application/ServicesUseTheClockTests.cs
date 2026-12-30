using Microsoft.Extensions.Logging.Abstractions;
using MotorcycleRental.Application.DTOs.Common;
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
        var turns18Today = new CreateDriverRequest("Driver One", "12345678000195", new DateTime(2012, 6, 10), "12345678901", CNHType.A);

        var response = await service.CreateAsync(turns18Today, Renting.Person);

        Assert.True(response.Success, string.Join("; ", response.Errors));
        Assert.Single(unitOfWork.Drivers.Items);
    }

    [Fact]
    public async Task The_motorcycle_service_checks_the_year_against_the_clock()
    {
        var unitOfWork = new FakeUnitOfWork();
        var service = new MotorcycleService(unitOfWork, new RunOnce(), new CreateMotorcycleRequestValidator(TenthOfJune2030), new UpdateMotorcyclePlateRequestValidator(), new PageRequestValidator(),
            NullLogger<MotorcycleService>.Instance, TenthOfJune2030);

        var response = await service.CreateAsync(new CreateMotorcycleRequest("MOTO-001", 2031, "Model A", "ABC1D23"));

        Assert.True(response.Success, string.Join("; ", response.Errors));
        Assert.Single(unitOfWork.Motorcycles.Items);
        Assert.Single(unitOfWork.Outbox.Items);
    }

    [Fact]
    public async Task The_rental_service_starts_the_rental_on_the_day_after_the_day_of_the_clock()
    {
        var today = new DateTime(2030, 6, 10);
        var unitOfWork = new FakeUnitOfWork();
        var driver = new Driver(Renting.Person.Subject, "Driver One", "12345678000195", new DateTime(1990, 5, 15), "12345678901", CNHType.A, today);
        driver.UpdateCNHImage("cnh/photo.png");
        var motorcycle = new Motorcycle("MOTO-001", 2030, "Model A", "ABC1D23", today);
        unitOfWork.Drivers.Items.Add(driver);
        unitOfWork.Motorcycles.Items.Add(motorcycle);
        var service = new RentalService(unitOfWork, new CreateRentalRequestValidator(), new SimulateReturnRequestValidator(), new ProcessReturnRequestValidator(), new PageRequestValidator(), NullLogger<RentalService>.Instance, TenthOfJune2030);

        var response = await service.CreateAsync(new CreateRentalRequest(motorcycle.Id, RentalPlan.Days7), Renting.Person);

        Assert.True(response.Success, string.Join("; ", response.Errors));
        Assert.Equal(new DateTime(2030, 6, 11), response.Data!.StartDate);
        Assert.Equal(new DateTime(2030, 6, 18), response.Data.ExpectedEndDate);
    }

    [Fact]
    public async Task The_rental_service_refuses_a_return_dated_before_the_day_of_its_clock()
    {
        var unitOfWork = new FakeUnitOfWork();
        var rental = Renting.Rental(RentalPlan.Days7, createdOn: new DateTime(2030, 6, 10));
        unitOfWork.Rentals.Items.Add(rental);
        var service = new RentalService(unitOfWork, new CreateRentalRequestValidator(), new SimulateReturnRequestValidator(), new ProcessReturnRequestValidator(), new PageRequestValidator(), NullLogger<RentalService>.Instance, FixedClock.On(2030, 6, 21));

        var refused = await service.ProcessReturnAsync(rental.Id, new ProcessReturnRequest(new DateTime(2030, 6, 18)), Renting.Person);

        Assert.Equal(ErrorKind.Refusal, refused.Kind);
        Assert.Equal(RentalStatus.Active, rental.Status);

        var onToday = await service.ProcessReturnAsync(rental.Id, new ProcessReturnRequest(new DateTime(2030, 6, 21)), Renting.Person);

        Assert.True(onToday.Success, string.Join("; ", onToday.Errors));
        Assert.Equal(360m, onToday.Data!.FinalAmount);
    }
}
