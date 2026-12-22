using FluentValidation.Results;
using MotorcycleRental.Application.DTOs.Motorcycle;
using MotorcycleRental.Application.Validators;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

public class CreateMotorcycleRequestValidatorTests
{
    private static ValidationResult Validate(CreateMotorcycleRequest request) =>
        new CreateMotorcycleRequestValidator(FixedClock.On(2030, 6, 10)).Validate(request);

    private static CreateMotorcycleRequest OfYear(int year) => new("MOTO-001", year, "Model A", "ABC1D23");

    [Theory]
    [InlineData(1900)]
    [InlineData(2030)]
    [InlineData(2031)]
    public void A_year_from_1900_to_next_year_is_accepted(int year)
    {
        Assert.True(Validate(OfYear(year)).IsValid);
    }

    [Theory]
    [InlineData(1899)]
    [InlineData(2032)]
    public void A_year_before_1900_or_after_next_year_is_refused(int year)
    {
        var result = Validate(OfYear(year));

        Assert.Equal(["Year must be between 1900 and 2031"], result.Errors.Select(e => e.ErrorMessage));
    }
}
