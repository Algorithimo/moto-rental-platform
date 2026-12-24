using FluentValidation.Results;
using MotorcycleRental.Application.DTOs.Driver;
using MotorcycleRental.Application.Validators;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

public class CreateDriverRequestValidatorTests
{
    private static readonly FixedClock TenthOfJune2030 = FixedClock.On(2030, 6, 10);

    private static CreateDriverRequest BornOn(int year, int month, int day) =>
        new("DRV-001", "Driver One", "12345678000195", new DateTime(year, month, day), "12345678901", CNHType.A);

    private static ValidationResult Validate(CreateDriverRequest request, TimeProvider? clock = null) =>
        new CreateDriverRequestValidator(clock ?? TenthOfJune2030).Validate(request);

    [Fact]
    public void A_driver_who_turns_18_today_is_accepted()
    {
        Assert.True(Validate(BornOn(2012, 6, 10)).IsValid);
    }

    [Fact]
    public void A_driver_one_day_short_of_18_is_refused()
    {
        var result = Validate(BornOn(2012, 6, 11));

        Assert.Equal(["Driver must be at least 18 years old"], result.Errors.Select(e => e.ErrorMessage));
    }

    [Fact]
    public void A_driver_born_on_29_February_turns_18_on_1_March_of_a_common_year()
    {
        var bornOnLeapDay = BornOn(2008, 2, 29);

        Assert.False(Validate(bornOnLeapDay, FixedClock.On(2026, 2, 28)).IsValid);
        Assert.True(Validate(bornOnLeapDay, FixedClock.On(2026, 3, 1)).IsValid);
    }

    private static CreateDriverRequest Valid() => BornOn(1990, 5, 15);

    private static IEnumerable<string> Errors(CreateDriverRequest request) => Validate(request).Errors.Select(e => e.ErrorMessage);

    [Fact]
    public void A_complete_request_is_accepted()
    {
        Assert.True(Validate(Valid()).IsValid);
    }

    [Fact]
    public void The_identifier_is_required_and_has_at_most_50_characters()
    {
        Assert.Equal(["Identifier is required"], Errors(Valid() with { Identifier = "" }));
        Assert.Empty(Errors(Valid() with { Identifier = new string('x', 50) }));
        Assert.Equal(["Identifier must not exceed 50 characters"], Errors(Valid() with { Identifier = new string('x', 51) }));
    }

    [Fact]
    public void The_name_has_from_3_to_200_characters()
    {
        Assert.Equal(["Name must have at least 3 characters"], Errors(Valid() with { Name = "Al" }));
        Assert.Empty(Errors(Valid() with { Name = "Ana" }));
        Assert.Empty(Errors(Valid() with { Name = new string('x', 200) }));
        Assert.Equal(["Name must not exceed 200 characters"], Errors(Valid() with { Name = new string('x', 201) }));
    }

    [Theory]
    [InlineData("12345678000195", true)]
    [InlineData("12.345.678/0001-95", true)]
    [InlineData("1234567800019", false)]
    public void The_company_number_has_14_digits(string cnpj, bool accepted)
    {
        Assert.Equal(accepted ? [] : ["CNPJ must have 14 digits"], Errors(Valid() with { CNPJ = cnpj }));
    }

    [Fact]
    public void A_company_number_of_one_repeated_digit_is_not_valid()
    {
        Assert.Equal(["CNPJ is not valid"], Errors(Valid() with { CNPJ = "11.111.111/1111-11" }));
    }

    [Fact]
    public void A_birth_date_of_more_than_100_years_ago_is_told_so_and_not_as_a_driver_under_18()
    {
        Assert.Empty(Errors(BornOn(1930, 6, 10)));
        Assert.Equal(["Birth date cannot be more than 100 years ago"], Errors(BornOn(1930, 6, 9)));
    }

    [Theory]
    [InlineData("12345678901", true)]
    [InlineData("1234567890", false)]
    public void The_licence_number_has_11_digits(string cnh, bool accepted)
    {
        Assert.Equal(accepted ? [] : ["CNH must have 11 digits"], Errors(Valid() with { CNHNumber = cnh }));
    }

    [Fact]
    public void The_licence_category_is_one_of_the_known_ones()
    {
        Assert.Equal(["Invalid CNH type"], Errors(Valid() with { CNHType = (CNHType)99 }));
    }

    [Fact]
    public void A_field_that_is_missing_is_called_required_and_nothing_else()
    {
        Assert.Equal(["Birth date is required"], Errors(Valid() with { BirthDate = null }));
        Assert.Equal(["CNPJ is required"], Errors(Valid() with { CNPJ = "" }));
        Assert.Equal(["CNH number is required"], Errors(Valid() with { CNHNumber = "" }));
        Assert.Equal(["Name is required"], Errors(Valid() with { Name = "" }));
    }

    [Fact]
    public void The_licence_category_is_required()
    {
        var result = Validate(BornOn(1990, 5, 15) with { CNHType = null });

        Assert.Equal(["CNH type is required: A, B or AB"], result.Errors.Select(e => e.ErrorMessage));
    }
}
