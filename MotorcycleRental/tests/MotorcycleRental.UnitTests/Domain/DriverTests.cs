using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Exceptions;

namespace MotorcycleRental.UnitTests.Domain;

public class DriverTests
{
    private static readonly DateTime Today = new(2030, 6, 10);

    private static Driver Driver(DateTime birthDate, CNHType category = CNHType.A) =>
        new(subject: "ana", "Driver One", "12345678000195", birthDate, "12345678901", category, today: Today);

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

    [Fact]
    public void A_driver_belongs_to_the_person_who_signed_up_and_to_nobody_else()
    {
        var driver = Driver(new DateTime(1990, 5, 15));

        Assert.True(driver.BelongsTo("ana"));
        Assert.False(driver.BelongsTo("bruno"));
        Assert.False(driver.BelongsTo("ANA"));
    }

    /// <summary>As the object mapper builds one that was stored before there was a sign-in.</summary>
    [Fact]
    public void A_driver_with_no_person_belongs_to_nobody()
    {
        var stored = (Driver)Activator.CreateInstance(typeof(Driver), nonPublic: true)!;

        Assert.False(stored.BelongsTo("ana"));
        Assert.False(stored.BelongsTo(""));
        Assert.False(stored.BelongsTo(null!));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void A_driver_who_signs_up_is_somebody(string? subject)
    {
        Assert.Throws<ArgumentException>(() =>
            new Driver(subject!, "Driver One", "12345678000195", new DateTime(1990, 5, 15), "12345678901", CNHType.A, Today));
    }

    [Fact]
    public void The_platform_makes_the_code_of_a_driver()
    {
        var driver = Driver(new DateTime(1990, 5, 15));

        Assert.Equal(driver.Id.ToString(), driver.Identifier);
    }
}
