using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Application.DTOs.Driver;
using MotorcycleRental.Application.DTOs.Motorcycle;
using MotorcycleRental.Application.DTOs.Rental;
using MotorcycleRental.Application.Services;
using MotorcycleRental.Application.Validators;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>
/// What each operation does with each exception: the ones it expects, with the whole answer and the whole entry, and
/// the ones it lets through (#280).
/// </summary>
public class EachOperationRefusalTests
{
    private static readonly FixedClock Clock = FixedClock.On(2030, 6, 10);

    private const string Rule = "BusinessRule";
    private const string Invalid = "InvalidOperation";
    private const string Conflict = "Conflict";
    private const string NotFound = "NotFound";

    private const string Message = "what the exception says";
    private const string DriverChanged = "The driver was changed or deleted by another request. Read it again and repeat the operation";
    private const string MotorcycleChanged = "The motorcycle was changed or deleted by another request. Read it again and repeat the operation";
    private const string RuleEntry = "Business rule violation: {Reason}";
    private const string PlateEntry = "Cannot update motorcycle plate: {Reason}";
    private const string ConflictEntry = "Conflict with another request";

    private readonly RecordingLogger<DriverService> _driverLog = new();
    private readonly RecordingLogger<MotorcycleService> _motorcycleLog = new();
    private readonly RecordingLogger<RentalService> _rentalLog = new();

    private IEnumerable<(string Text, Exception? Exception, LogLevel Level, string Template)> Entries =>
        _driverLog.Entries.Concat(_motorcycleLog.Entries).Concat(_rentalLog.Entries);

    private static Exception Failure(string thrown) => thrown switch
    {
        Rule => new BusinessRuleException("TEST", Message),
        Invalid => new InvalidDomainOperationException(Message),
        Conflict => new ConcurrencyConflictException(Message),
        _ => new EntityNotFoundException("Motorcycle", Guid.Empty),
    };

    /// <summary>After a refusal the sign-up asks the database one more question, so for it only the save fails.</summary>
    private static IUnitOfWork DatabaseThatRefuses(string operation, Exception failure) =>
        operation == "sign-up" ? new FakeUnitOfWork { NextCommitFailsWith = failure } : new FailingUnitOfWork(failure);

    private async Task<(ErrorKind Kind, IEnumerable<string> Errors)> RunAsync(string operation, IUnitOfWork database)
    {
        var drivers = new DriverService(database, new RecordingStorage(), new CreateDriverRequestValidator(Clock), _driverLog, Clock);
        var motorcycles = new MotorcycleService(database, new RunOnce(), new CreateMotorcycleRequestValidator(Clock),
            new UpdateMotorcyclePlateRequestValidator(), new PageRequestValidator(), _motorcycleLog, Clock);
        var rentals = new RentalService(database, new CreateRentalRequestValidator(), new SimulateReturnRequestValidator(),
            new ProcessReturnRequestValidator(), new PageRequestValidator(), _rentalLog, Clock);
        var id = Guid.NewGuid();
        var day = new DateTime(2030, 6, 20);

        static async Task<(ErrorKind, IEnumerable<string>)> Of<T>(Task<ApiResponse<T>> answer)
        {
            var response = await answer;
            return (response.Kind, response.Errors);
        }

        return operation switch
        {
            "sign-up" => await Of(drivers.CreateAsync(new CreateDriverRequest("Driver One", "12345678000195", new DateTime(1990, 5, 15), "12345678901", CNHType.A), Renting.Person)),
            "photo" => await Of(drivers.UpdateCNHImageAsync(id, new UpdateDriverCNHImageRequest { ImageStream = new MemoryStream(Photos.Png), FileName = "licence.png" }, Renting.Person)),
            "registration" => await Of(motorcycles.CreateAsync(new CreateMotorcycleRequest("MOTO-001", 2030, "Model A", "ABC1D23"))),
            "plate" => await Of(motorcycles.UpdatePlateAsync(id, new UpdateMotorcyclePlateRequest("XYZ9K88"))),
            "delete" => await Of(motorcycles.DeleteAsync(id)),
            "rental" => await Of(rentals.CreateAsync(new CreateRentalRequest(id, RentalPlan.Days7), Renting.Person)),
            "simulation" => await Of(rentals.SimulateReturnAsync(id, new SimulateReturnRequest(day), Renting.Person)),
            "return" => await Of(rentals.ProcessReturnAsync(id, new ProcessReturnRequest(day), Renting.Person)),
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };
    }

    // a sentence that is null is the message of the exception
    [Theory]
    [InlineData("sign-up", Rule, ErrorKind.Refusal, null, RuleEntry, false)]
    [InlineData("photo", Rule, ErrorKind.Refusal, null, RuleEntry, false)]
    [InlineData("photo", Conflict, ErrorKind.Refusal, DriverChanged, ConflictEntry, true)]
    [InlineData("registration", Rule, ErrorKind.Refusal, null, RuleEntry, false)]
    [InlineData("plate", Invalid, ErrorKind.Refusal, null, PlateEntry, false)]
    [InlineData("plate", Rule, ErrorKind.Refusal, null, PlateEntry, false)]
    [InlineData("plate", Conflict, ErrorKind.Refusal, MotorcycleChanged, ConflictEntry, true)]
    [InlineData("delete", Rule, ErrorKind.Refusal, null, "Cannot delete motorcycle", true)]
    [InlineData("delete", Conflict, ErrorKind.Refusal, MotorcycleChanged, ConflictEntry, true)]
    [InlineData("rental", NotFound, ErrorKind.NotFound, null, "Rental of a record deleted at the same moment", true)]
    [InlineData("rental", Conflict, ErrorKind.Refusal, MotorcycleChanged, ConflictEntry, true)]
    [InlineData("rental", Rule, ErrorKind.Refusal, null, RuleEntry, false)]
    [InlineData("simulation", Invalid, ErrorKind.Refusal, null, "Cannot simulate return: {Reason}", false)]
    [InlineData("return", Invalid, ErrorKind.Refusal, null, "Cannot process return: {Reason}", false)]
    [InlineData("return", Conflict, ErrorKind.Refusal, "Rental is not active", "Rental returned by another request at the same moment", true)]
    [InlineData("return", Rule, ErrorKind.Refusal, null, "Rental returned by another request at the same moment", true)]
    public async Task An_expected_refusal_keeps_its_kind_its_sentence_and_its_entry(
        string operation, string thrown, ErrorKind kind, string? sentence, string template, bool keepsTheException)
    {
        var failure = Failure(thrown);

        var answer = await RunAsync(operation, DatabaseThatRefuses(operation, failure));

        var entry = Assert.Single(Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal(template, entry.Template);
        Assert.Equal(template.Replace("{Reason}", failure.Message), entry.Text);
        Assert.Same(keepsTheException ? failure : null, entry.Exception);
        Assert.Equal(kind, answer.Kind);
        Assert.Equal(sentence ?? failure.Message, Assert.Single(answer.Errors));
    }

    /// <summary>
    /// Two sign-ups of one person with the same documents break three indexes, and the database names one of them: the
    /// refused request is told what it would be told if it had come later.
    /// </summary>
    [Fact]
    public async Task A_sign_up_refused_while_the_person_became_a_driver_is_told_that_the_person_is_one()
    {
        var database = new FakeUnitOfWork { NextCommitFailsWith = Failure(Rule) };
        database.BeforeTheCommit = () => database.Drivers.Items.Add(Renting.Driver());

        var answer = await RunAsync("sign-up", database);

        Assert.Equal(ErrorKind.Refusal, answer.Kind);
        Assert.Equal("You are already registered as a driver", Assert.Single(answer.Errors));
    }

    [Theory]
    [InlineData("sign-up", Conflict)]
    [InlineData("sign-up", Invalid)]
    [InlineData("sign-up", NotFound)]
    [InlineData("photo", Invalid)]
    [InlineData("photo", NotFound)]
    [InlineData("registration", Conflict)]
    [InlineData("registration", Invalid)]
    [InlineData("registration", NotFound)]
    [InlineData("plate", NotFound)]
    [InlineData("delete", Invalid)]
    [InlineData("delete", NotFound)]
    [InlineData("rental", Invalid)]
    [InlineData("simulation", Rule)]
    [InlineData("simulation", Conflict)]
    [InlineData("simulation", NotFound)]
    [InlineData("return", NotFound)]
    public async Task An_exception_the_operation_does_not_expect_leaves_it_and_writes_nothing(string operation, string thrown)
    {
        var failure = Failure(thrown);

        var left = await Assert.ThrowsAnyAsync<Exception>(() => RunAsync(operation, DatabaseThatRefuses(operation, failure)));

        Assert.Same(failure, left);
        Assert.Empty(Entries);
    }
}
