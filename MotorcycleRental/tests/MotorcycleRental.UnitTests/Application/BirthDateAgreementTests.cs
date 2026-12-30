using System.Globalization;
using MotorcycleRental.Application.DTOs.Driver;
using MotorcycleRental.Application.Validators;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>The request and the entity are asked about the same birth date, and give the same verdict.</summary>
public class BirthDateAgreementTests
{
    private const string Under18 = "Driver must be at least 18 years old";
    private const string Over100 = "Birth date cannot be more than 100 years ago";

    /// <summary>Each day in each form, with the answer of the request: none when the date is accepted.</summary>
    public static TheoryData<string, string, string?> Dates()
    {
        var days = new (string Today, string Born, string? Refusal)[]
        {
            // the 18th birthday: the day before it, the day and the day after
            ("2026-12-25", "2008-12-26", Under18),
            ("2026-12-25", "2008-12-25", null),
            ("2026-12-25", "2008-12-24", null),
            // the limit of 100 years: one day past it, the day and one day inside it
            ("2026-12-25", "1926-12-24", Over100),
            ("2026-12-25", "1926-12-25", null),
            ("2026-12-25", "1926-12-26", null),
            // a today that not every year has
            ("2028-02-29", "2010-03-01", Under18),
            ("2028-02-29", "2010-02-28", null),
            ("2028-02-29", "1928-02-28", Over100),
            ("2028-02-29", "1928-02-29", null),
            // born on 29 February: in a year without that day the 18th birthday is on 1 March
            ("2026-02-28", "2008-02-29", Under18),
            ("2026-03-01", "2008-02-29", null)
        };

        var data = new TheoryData<string, string, string?>();
        foreach (var (today, born, refusal) in days)
            foreach (var hour in new[] { "", "T00:00:00", "T10:00:00", "T23:59:59", "T10:00:00Z" })
                data.Add(today, born + hour, refusal);
        return data;
    }

    [Theory]
    [MemberData(nameof(Dates))]
    public void The_request_and_the_entity_give_the_same_verdict_on_a_birth_date(string today, string sent, string? refusal)
    {
        var day = DateTime.Parse(today, CultureInfo.InvariantCulture);
        var birthDate = DateTime.Parse(sent, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        var request = new CreateDriverRequest("DRV-001", "Driver One", "12345678000195", birthDate, "12345678901", CNHType.A);

        var answer = new CreateDriverRequestValidator(FixedClock.On(day.Year, day.Month, day.Day)).Validate(request);
        var thrown = Record.Exception(() =>
            new Driver(Renting.Person.Subject, "Driver One", "12345678000195", birthDate, "12345678901", CNHType.A, today: day));

        Assert.Equal(refusal is null ? [] : [refusal], answer.Errors.Select(e => e.ErrorMessage));
        if (refusal is null)
            Assert.Null(thrown);
        else
            Assert.Equal("DRIVER_INVALID", Assert.IsType<BusinessRuleException>(thrown).Code);
    }
}
