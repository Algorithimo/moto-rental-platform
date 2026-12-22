using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Exceptions;

namespace MotorcycleRental.UnitTests.Domain;

public class DriverTests
{
    private static readonly DateTime Today = new(2030, 6, 10);

    private static Driver Driver(DateTime birthDate, CNHType category = CNHType.A) =>
        new("DRV-001", "Driver One", "12345678000195", birthDate, "12345678901", category, today: Today);

    [Fact]
    public void A_driver_who_turns_18_today_is_accepted()
    {
        Assert.Equal(new DateTime(2012, 6, 10), Driver(new DateTime(2012, 6, 10)).BirthDate);
    }

    [Fact]
    public void A_driver_one_day_short_of_18_is_refused()
    {
        var error = Assert.Throws<BusinessRuleException>(() => Driver(new DateTime(2012, 6, 11)));

        Assert.Equal("DRIVER_INVALID", error.Code);
        Assert.Equal("Driver must be at least 18 years old", error.Message);
    }

    [Theory]
    [InlineData(CNHType.A, true)]
    [InlineData(CNHType.AB, true)]
    [InlineData(CNHType.B, false)]
    public void Only_a_driver_with_category_A_or_AB_can_rent(CNHType category, bool canRent)
    {
        Assert.Equal(canRent, Driver(new DateTime(1990, 5, 15), category).CanRent());
    }
}
