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
}
