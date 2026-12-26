using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;

namespace MotorcycleRental.UnitTests.Domain;

/// <summary>A birth date is a day of the calendar: the hour it is sent with changes no rule of age.</summary>
public class DriverBirthDateTests
{
    private static readonly DateTime Today = new(2026, 12, 25);

    private static Driver Born(DateTime birthDate) =>
        new("DRV-001", "Driver One", "12345678000195", birthDate, "12345678901", CNHType.A, today: Today);

    [Fact]
    public void On_the_18th_birthday_a_birth_date_with_an_hour_is_accepted()
    {
        Assert.Equal(new DateTime(2008, 12, 25), Born(new DateTime(2008, 12, 25, 10, 0, 0)).BirthDate);
    }
}
