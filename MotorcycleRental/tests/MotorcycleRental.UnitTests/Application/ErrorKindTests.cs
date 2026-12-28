using Microsoft.Extensions.Logging.Abstractions;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Application.DTOs.Driver;
using MotorcycleRental.Application.DTOs.Motorcycle;
using MotorcycleRental.Application.DTOs.Notification;
using MotorcycleRental.Application.DTOs.Rental;
using MotorcycleRental.Application.Services;
using MotorcycleRental.Application.Validators;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>What a service answers when it says no, and what it does when it cannot do the work (#163).</summary>
public class ErrorKindTests
{
    private static readonly FixedClock TenthOfJune2030 = FixedClock.On(2030, 6, 10);

    private readonly FakeUnitOfWork _unitOfWork = new();

    private DriverService Drivers() => new(_unitOfWork, new RecordingStorage(), new CreateDriverRequestValidator(TenthOfJune2030),
        NullLogger<DriverService>.Instance, TenthOfJune2030);

    private MotorcycleService Motorcycles() => new(_unitOfWork, new RunOnce(),
        new CreateMotorcycleRequestValidator(TenthOfJune2030), new UpdateMotorcyclePlateRequestValidator(), new PageRequestValidator(), NullLogger<MotorcycleService>.Instance, TenthOfJune2030);

    private RentalService Rentals() => new(_unitOfWork, new CreateRentalRequestValidator(), new SimulateReturnRequestValidator(),
        new ProcessReturnRequestValidator(), new PageRequestValidator(), NullLogger<RentalService>.Instance, TenthOfJune2030);

    private NotificationService Notifications() => new(_unitOfWork, new PageRequestValidator());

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

        Assert.Equal(["The driver was changed or deleted by another request. Read it again and repeat the operation"], photo.Errors);
        Assert.Equal(["The motorcycle was changed or deleted by another request. Read it again and repeat the operation"], plate.Errors);
        Assert.Equal(["The motorcycle was changed or deleted by another request. Read it again and repeat the operation"], delete.Errors);
        Assert.Equal([ErrorKind.Refusal, ErrorKind.Refusal, ErrorKind.Refusal], new[] { photo.Kind, plate.Kind, delete.Kind });
    }

    [Fact]
    public async Task The_driver_service_states_the_kind_of_each_answer_that_is_not_a_success()
    {
        var driver = StoredDriver();
        var valid = new CreateDriverRequest("DRV-002", "Driver Two", "12345678000195", new DateTime(1990, 5, 15), "10987654321", CNHType.A);

        Assert.Equal(ErrorKind.Validation, (await Drivers().CreateAsync(valid with { Identifier = "" })).Kind);
        Assert.Equal(ErrorKind.Refusal, (await Drivers().CreateAsync(valid)).Kind);
        Assert.Equal(ErrorKind.NotFound, (await Drivers().GetByIdAsync(Guid.NewGuid())).Kind);
        Assert.Equal(ErrorKind.Validation, (await Drivers().UpdateCNHImageAsync(driver.Id, Photo("cnh.gif"))).Kind);
        Assert.Equal(ErrorKind.None, (await Drivers().GetByIdAsync(driver.Id)).Kind);
    }

    [Fact]
    public async Task The_motorcycle_service_states_the_kind_of_each_answer_that_is_not_a_success()
    {
        var motorcycle = StoredMotorcycle();

        Assert.Equal(ErrorKind.Validation, (await Motorcycles().CreateAsync(new CreateMotorcycleRequest("", 2030, "Model A", "XYZ9876"))).Kind);
        Assert.Equal(ErrorKind.Refusal, (await Motorcycles().CreateAsync(new CreateMotorcycleRequest("MOTO-002", 2030, "Model A", "ABC1D23"))).Kind);
        Assert.Equal(ErrorKind.NotFound, (await Motorcycles().DeleteAsync(Guid.NewGuid())).Kind);
        Assert.Equal(ErrorKind.Validation, (await Motorcycles().UpdatePlateAsync(motorcycle.Id, new UpdateMotorcyclePlateRequest("NOT-A-PLATE"))).Kind);
        Assert.Equal(ErrorKind.None, (await Motorcycles().DeleteAsync(motorcycle.Id)).Kind);
    }

    [Fact]
    public async Task The_rental_service_states_the_kind_of_each_answer_that_is_not_a_success()
    {
        var driver = StoredDriver(CNHType.B);
        var motorcycle = StoredMotorcycle();
        var rental = Renting.Rental(RentalPlan.Days7, new DateTime(2030, 6, 10));
        _unitOfWork.Rentals.Items.Add(rental);
        var beforeTheStart = new DateTime(2030, 6, 1);

        Assert.Equal(ErrorKind.Validation, (await Rentals().CreateAsync(new CreateRentalRequest(Guid.Empty, motorcycle.Id, RentalPlan.Days7))).Kind);
        Assert.Equal(ErrorKind.NotFound, (await Rentals().CreateAsync(new CreateRentalRequest(Guid.NewGuid(), motorcycle.Id, RentalPlan.Days7))).Kind);
        Assert.Equal(ErrorKind.Refusal, (await Rentals().CreateAsync(new CreateRentalRequest(driver.Id, motorcycle.Id, RentalPlan.Days7))).Kind);
        Assert.Equal(ErrorKind.Refusal, (await Rentals().SimulateReturnAsync(rental.Id, new SimulateReturnRequest(beforeTheStart))).Kind);
        Assert.Equal(ErrorKind.Refusal, (await Rentals().ProcessReturnAsync(rental.Id, new ProcessReturnRequest(beforeTheStart))).Kind);
        Assert.Equal(ErrorKind.NotFound, (await Rentals().ProcessReturnAsync(Guid.NewGuid(), new ProcessReturnRequest(beforeTheStart))).Kind);
    }

    [Fact]
    public async Task The_notification_service_states_that_a_wrong_page_is_an_invalid_request()
    {
        Assert.Equal(ErrorKind.Validation, (await Notifications().ListAsync(new PageRequest(Page: 0))).Kind);
    }

    [Fact]
    public async Task The_motorcycle_service_states_that_a_wrong_page_is_an_invalid_request()
    {
        var motorcycles = new MotorcycleService(_unitOfWork, new RunOnce(), new CreateMotorcycleRequestValidator(TenthOfJune2030),
            new UpdateMotorcyclePlateRequestValidator(), new PageRequestValidator(), NullLogger<MotorcycleService>.Instance, TenthOfJune2030);

        Assert.Equal(ErrorKind.Validation, (await motorcycles.GetAllAsync(null, new PageRequest(Page: 0))).Kind);
    }

    [Fact]
    public async Task The_rental_service_states_that_a_wrong_page_is_an_invalid_request()
    {
        Assert.Equal(ErrorKind.Validation, (await Rentals().GetByDriverIdAsync(Guid.NewGuid(), new PageRequest(Page: 0))).Kind);
    }

    [Fact]
    public async Task A_failure_of_the_database_leaves_every_service_as_the_exception_it_is()
    {
        var database = new UnreachableDatabase();
        var drivers = new DriverService(database, new RecordingStorage(), new CreateDriverRequestValidator(TenthOfJune2030),
            NullLogger<DriverService>.Instance, TenthOfJune2030);
        var motorcycles = new MotorcycleService(database, new RunOnce(),
            new CreateMotorcycleRequestValidator(TenthOfJune2030), new UpdateMotorcyclePlateRequestValidator(), new PageRequestValidator(), NullLogger<MotorcycleService>.Instance, TenthOfJune2030);
        var rentals = new RentalService(database, new CreateRentalRequestValidator(), new SimulateReturnRequestValidator(),
            new ProcessReturnRequestValidator(), new PageRequestValidator(), NullLogger<RentalService>.Instance, TenthOfJune2030);
        var notifications = new NotificationService(database, new PageRequestValidator());
        var id = Guid.NewGuid();
        var day = new DateTime(2030, 6, 20);

        Func<Task>[] operations =
        [
            () => drivers.CreateAsync(new CreateDriverRequest("DRV-001", "Driver One", "12345678000195", new DateTime(1990, 5, 15), "12345678901", CNHType.A)),
            () => drivers.GetByIdAsync(id),
            () => drivers.GetByIdentifierAsync("DRV-001"),
            () => drivers.UpdateCNHImageAsync(id, Photo()),
            () => motorcycles.CreateAsync(new CreateMotorcycleRequest("MOTO-001", 2030, "Model A", "ABC1D23")),
            () => motorcycles.GetByIdAsync(id),
            () => motorcycles.GetAllAsync(null, new PageRequest()),
            () => motorcycles.GetAvailableAsync(new PageRequest()),
            () => motorcycles.UpdatePlateAsync(id, new UpdateMotorcyclePlateRequest("XYZ9876")),
            () => motorcycles.DeleteAsync(id),
            () => rentals.CreateAsync(new CreateRentalRequest(id, id, RentalPlan.Days7)),
            () => rentals.GetByIdAsync(id),
            () => rentals.SimulateReturnAsync(id, new SimulateReturnRequest(day)),
            () => rentals.ProcessReturnAsync(id, new ProcessReturnRequest(day)),
            () => rentals.GetByDriverIdAsync(id, new PageRequest()),
            () => notifications.ListAsync(new PageRequest()),
        ];

        foreach (var operation in operations)
        {
            await Assert.ThrowsAsync<DatabaseUnreachableException>(operation);
        }
    }

    private sealed class DatabaseUnreachableException : Exception;

    private sealed class UnreachableDatabase : IUnitOfWork
    {
        public IMotorcycleRepository Motorcycles => throw new DatabaseUnreachableException();
        public IDriverRepository Drivers => throw new DatabaseUnreachableException();
        public IRentalRepository Rentals => throw new DatabaseUnreachableException();
        public IMotorcycleEventRepository MotorcycleEvents => throw new DatabaseUnreachableException();
        public IOutboxRepository Outbox => throw new DatabaseUnreachableException();
        public Task<int> CommitAsync() => throw new DatabaseUnreachableException();
        public void DiscardChanges() { }
        public Task RollbackAsync() => Task.CompletedTask;
        public void Dispose() { }
    }
}
