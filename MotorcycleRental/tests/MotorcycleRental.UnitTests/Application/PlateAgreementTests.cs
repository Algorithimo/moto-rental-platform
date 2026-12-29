using FluentValidation.Results;
using MotorcycleRental.Application.DTOs.Motorcycle;
using MotorcycleRental.Application.Validators;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

public class PlateAgreementTests
{
    private const string Required = "Plate is required";
    private const string Format = "Plate must be in format ABC1234 or ABC1D23";

    // The registration and the change of plate are asked about the same plates, and have to say the same
    [Theory]
    [InlineData("ABC1234", null)]
    [InlineData("ABC1D23", null)]
    [InlineData("abc1234", null)]
    [InlineData("abc1d23", null)]
    [InlineData("  ABC1D23  ", null)]
    [InlineData("  abc1d23  ", null)]
    [InlineData("ABC-1234", Format)]
    [InlineData("AB1234", Format)]
    [InlineData("", Required)]
    [InlineData("   ", Required)]
    [InlineData(null, Required)]
    public void Both_paths_give_one_verdict_about_a_plate(string? plate, string? refusal)
    {
        var registration = new CreateMotorcycleRequestValidator(FixedClock.On(2030, 6, 10))
            .Validate(new CreateMotorcycleRequest("MOTO-001", 2030, "Model A", plate!));
        var change = new UpdateMotorcyclePlateRequestValidator().Validate(new UpdateMotorcyclePlateRequest(plate!));

        string[] expected = refusal is null ? [] : [refusal];
        Assert.Equal(expected, Messages(registration));
        Assert.Equal(expected, Messages(change));
    }

    private static IEnumerable<string> Messages(ValidationResult result) => result.Errors.Select(e => e.ErrorMessage);
}
