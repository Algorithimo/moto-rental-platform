using System.Globalization;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;

namespace MotorcycleRental.UnitTests.Domain;

/// <summary>A birth date is a day of the calendar: the hour it is sent with changes no rule of age.</summary>
public class DriverBirthDateTests
{
    private static readonly DateTime Today = new(2026, 12, 25);

    private static Driver Born(DateTime birthDate) =>
        new(subject: "ana", "Driver One", "12345678000195", birthDate, "12345678901", CNHType.A, today: Today);

    /// <summary>The forms a date reaches the entity in; one sent with an offset arrives as a day, with no hour.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("T00:00:00")]
    [InlineData("T10:00:00")]
    [InlineData("T23:59:59")]
    [InlineData("T10:00:00Z")]
    public void On_the_18th_birthday_a_birth_date_is_accepted_in_each_form_and_kept_as_the_day(string hour)
    {
        var birthDate = Born(Sent("2008-12-25" + hour)).BirthDate;

        Assert.Equal(new DateTime(2008, 12, 25), birthDate);
        Assert.Equal(DateTimeKind.Unspecified, birthDate.Kind);
    }

    /// <summary>As the API reads it: one ending in "Z" is marked as UTC and is not converted.</summary>
    private static DateTime Sent(string text) =>
        DateTime.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
}
