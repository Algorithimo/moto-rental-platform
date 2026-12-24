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

    private static IEnumerable<string> Errors(CreateMotorcycleRequest request) => Validate(request).Errors.Select(e => e.ErrorMessage);

    [Fact]
    public void The_identifier_the_year_and_the_model_are_required()
    {
        Assert.Equal(["Year is required"], Errors(OfYear(2030) with { Year = null }));
        Assert.Equal(["Identifier is required"], Errors(OfYear(2030) with { Identifier = "" }));
        Assert.Equal(["Model is required"], Errors(OfYear(2030) with { Model = "" }));
    }

    [Fact]
    public void The_identifier_has_at_most_50_and_the_model_at_most_100_characters()
    {
        Assert.Empty(Errors(OfYear(2030) with { Identifier = new string('x', 50), Model = new string('x', 100) }));
        Assert.Equal(["Identifier must not exceed 50 characters"], Errors(OfYear(2030) with { Identifier = new string('x', 51) }));
        Assert.Equal(["Model must not exceed 100 characters"], Errors(OfYear(2030) with { Model = new string('x', 101) }));
    }

    [Theory]
    [InlineData("ABC1234", true)]
    [InlineData("ABC1D23", true)]
    [InlineData("TEST2024", false)]
    [InlineData("AB1234", false)]
    public void The_plate_follows_one_of_the_two_formats(string plate, bool accepted)
    {
        Assert.Equal(accepted ? [] : ["Plate must be in format ABC1234 or ABC1D23"], Errors(OfYear(2030) with { Plate = plate }));
    }
}
