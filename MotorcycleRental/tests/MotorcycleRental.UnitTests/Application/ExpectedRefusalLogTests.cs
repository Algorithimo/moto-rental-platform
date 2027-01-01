using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Application.DTOs.Driver;
using MotorcycleRental.Application.DTOs.Motorcycle;
using MotorcycleRental.Application.DTOs.Rental;
using MotorcycleRental.Application.Services;
using MotorcycleRental.Application.Validators;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>
/// An expected refusal is a normal answer: the log keeps its message and not the exception. What nobody expected
/// keeps its stack (#256).
/// </summary>
public class ExpectedRefusalLogTests : IDisposable
{
    private static readonly DateTime Today = new(2026, 3, 1);
    private static readonly FixedClock Clock = FixedClock.On(2026, 3, 1);

    private readonly FakeUnitOfWork _unitOfWork = new();

    public void Dispose() => _unitOfWork.Dispose();
    private readonly RecordingLogger<DriverService> _driverLog = new();
    private readonly RecordingLogger<MotorcycleService> _motorcycleLog = new();
    private readonly RecordingLogger<RentalService> _rentalLog = new();

    private DriverService Drivers() => new(_unitOfWork, new RecordingStorage(), new CreateDriverRequestValidator(Clock), _driverLog, Clock);

    private MotorcycleService Motorcycles() => new(_unitOfWork, new RunOnce(), new CreateMotorcycleRequestValidator(Clock),
        new UpdateMotorcyclePlateRequestValidator(), new PageRequestValidator(), _motorcycleLog, Clock);

    private RentalService Rentals() => new(_unitOfWork, new CreateRentalRequestValidator(), new SimulateReturnRequestValidator(),
        new ProcessReturnRequestValidator(), new PageRequestValidator(), _rentalLog, Clock);

    private (Driver Driver, Motorcycle Motorcycle) Parties()
    {
        var (driver, motorcycle) = (Renting.Driver(), Renting.Motorcycle());
        _unitOfWork.Drivers.Items.Add(driver);
        _unitOfWork.Motorcycles.Items.Add(motorcycle);
        return (driver, motorcycle);
    }

    private Rental Rented()
    {
        var rental = Renting.Rental(RentalPlan.Days7, Today);
        _unitOfWork.Rentals.Items.Add(rental);
        return rental;
    }

    private static readonly BusinessRuleException Refused = new("TEST", "Refused by the database");

    [Theory]
    [InlineData("sign-up", "Refused by the database")]
    [InlineData("photo", "Refused by the database")]
    [InlineData("registration", "Plate already exists")]
    [InlineData("plate change", "Cannot update plate while motorcycle has active rentals")]
    [InlineData("rental", "Motorcycle is not available")]
    [InlineData("simulation", "Return date cannot be before the rental start date")]
    [InlineData("return", "Rental is not active")]
    public async Task An_expected_refusal_writes_its_message_and_no_exception(string operation, string message)
    {
        ErrorKind? kind;
        IEnumerable<string> errors;
        void Answer<T>(ApiResponse<T> response) => (kind, errors) = (response.Kind, response.Errors);
        kind = null;
        errors = [];

        switch (operation)
        {
            case "sign-up":
                _unitOfWork.NextCommitFailsWith = Refused;
                Answer(await Drivers().CreateAsync(new CreateDriverRequest("Driver One", "12345678000195", new DateTime(1990, 5, 15), "12345678901", CNHType.A), Renting.Person));
                break;
            case "photo":
                var (driver, _) = Parties();
                _unitOfWork.NextCommitFailsWith = Refused;
                Answer(await Drivers().UpdateCNHImageAsync(driver.Id, new UpdateDriverCNHImageRequest { ImageStream = new MemoryStream(Photos.Png), FileName = "licence.png" }, Renting.Person));
                break;
            case "registration":
                Parties();
                Answer(await Motorcycles().CreateAsync(new CreateMotorcycleRequest("MOTO-002", 2024, "Model A", "ABC1D23")));
                break;
            case "plate change":
                var rented = Parties();
                Rental.Create(rented.Driver, rented.Motorcycle, RentalPlan.Days7, Today);
                Answer(await Motorcycles().UpdatePlateAsync(rented.Motorcycle.Id, new UpdateMotorcyclePlateRequest("XYZ9K88")));
                break;
            case "rental":
                var taken = Parties();
                Rental.Create(Renting.Driver(), taken.Motorcycle, RentalPlan.Days7, Today);
                Answer(await Rentals().CreateAsync(new CreateRentalRequest(taken.Motorcycle.Id, RentalPlan.Days7), Renting.Person));
                break;
            case "simulation":
                Answer(await Rentals().SimulateReturnAsync(Rented().Id, new SimulateReturnRequest(Today), Renting.Person));
                break;
            default:
                var returned = Rented();
                Assert.True((await Rentals().ProcessReturnAsync(returned.Id, new ProcessReturnRequest(new DateTime(2026, 3, 8)), Renting.Person)).Success);
                _rentalLog.Entries.Clear();
                Answer(await Rentals().ProcessReturnAsync(returned.Id, new ProcessReturnRequest(new DateTime(2026, 3, 8)), Renting.Person));
                break;
        }

        var entry = Assert.Single(Entries);
        Assert.Null(entry.Exception);
        Assert.Contains(message, entry.Text);
        Assert.Equal(ErrorKind.Refusal, kind);
        Assert.Equal(message, Assert.Single(errors));
    }

    [Theory]
    [InlineData("photo", nameof(ConcurrencyConflictException))]
    [InlineData("plate change", nameof(ConcurrencyConflictException))]
    [InlineData("delete", nameof(ConcurrencyConflictException))]
    [InlineData("rental", nameof(ConcurrencyConflictException))]
    [InlineData("return", nameof(ConcurrencyConflictException))]
    [InlineData("rental", nameof(EntityNotFoundException))]
    [InlineData("delete", nameof(BusinessRuleException))]
    public async Task What_nobody_expected_keeps_its_exception(string operation, string thrown)
    {
        Exception failure = thrown switch
        {
            nameof(ConcurrencyConflictException) => new ConcurrencyConflictException("kept by another request"),
            nameof(EntityNotFoundException) => new EntityNotFoundException("Motorcycle", Guid.Empty),
            _ => Refused,
        };
        var rental = operation == "return" ? Rented() : null;
        var (driver, motorcycle) = Parties();
        _unitOfWork.NextCommitFailsWith = failure;

        switch (operation)
        {
            case "photo":
                await Drivers().UpdateCNHImageAsync(driver.Id, new UpdateDriverCNHImageRequest { ImageStream = new MemoryStream(Photos.Png), FileName = "licence.png" }, Renting.Person);
                break;
            case "plate change":
                await Motorcycles().UpdatePlateAsync(motorcycle.Id, new UpdateMotorcyclePlateRequest("XYZ9K88"));
                break;
            case "delete":
                await Motorcycles().DeleteAsync(motorcycle.Id);
                break;
            case "rental":
                await Rentals().CreateAsync(new CreateRentalRequest(motorcycle.Id, RentalPlan.Days7), Renting.Person);
                break;
            default:
                await Rentals().ProcessReturnAsync(rental!.Id, new ProcessReturnRequest(new DateTime(2026, 3, 8)), Renting.Person);
                break;
        }

        Assert.Same(failure, Assert.Single(Entries).Exception);
    }

    private IEnumerable<(string Text, Exception? Exception, LogLevel Level, string Template)> Entries =>
        _driverLog.Entries.Concat(_motorcycleLog.Entries).Concat(_rentalLog.Entries);
}
