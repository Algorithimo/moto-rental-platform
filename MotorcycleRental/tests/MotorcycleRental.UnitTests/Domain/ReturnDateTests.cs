using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Domain;

/// <summary>
/// A return date is a day of the calendar. The rental of 7 days starts on 2 March 2026 and is expected back on the 9th.
/// </summary>
public class ReturnDateTests
{
    private static Rental ARental() => Renting.Rental(RentalPlan.Days7, createdOn: new DateTime(2026, 3, 1));

    /// <summary>The same day written with no hour, at 10:00, at the last second, as UTC and as local time.</summary>
    private static DateTime[] FormsOf(int day) =>
    [
        new(2026, 3, day),
        new(2026, 3, day, 10, 0, 0),
        new(2026, 3, day, 23, 59, 59),
        new(2026, 3, day, 10, 0, 0, DateTimeKind.Utc),
        new(2026, 3, day, 10, 0, 0, DateTimeKind.Local)
    ];

    [Fact]
    public void A_return_keeps_the_day_of_the_date_sent_with_no_hour_and_no_time_zone()
    {
        foreach (var sent in FormsOf(9))
        {
            var rental = ARental();

            rental.ProcessReturn(sent, today: new DateTime(2026, 3, 2));

            Assert.Equal(new DateTime(2026, 3, 9), rental.ReturnDate);
            Assert.Equal(DateTimeKind.Unspecified, rental.ReturnDate!.Value.Kind);
        }
    }

    [Fact]
    public void A_simulated_return_answers_the_day_of_the_date_sent()
    {
        foreach (var sent in FormsOf(9))
        {
            var simulated = ARental().SimulateReturn(sent);

            Assert.Equal(new DateTime(2026, 3, 9), simulated.ReturnDate);
            Assert.Equal(DateTimeKind.Unspecified, simulated.ReturnDate.Kind);
        }
    }

    [Theory]
    [InlineData(2, 36, 0, 66)]
    [InlineData(8, 6, 0, 186)]
    [InlineData(9, 0, 0, 210)]
    [InlineData(10, 0, 50, 260)]
    public void The_hour_of_a_return_changes_no_amount_and_no_status(int day, int penalty, int additional, int final)
    {
        foreach (var sent in FormsOf(day))
        {
            var rental = ARental();

            var simulated = rental.SimulateReturn(sent);
            rental.ProcessReturn(sent, today: new DateTime(2026, 3, day));

            Assert.Equal((penalty, additional, final), (simulated.PenaltyAmount, simulated.AdditionalAmount, simulated.FinalAmount));
            Assert.Equal((penalty, additional, final), (rental.PenaltyAmount, rental.AdditionalAmount, rental.FinalAmount));
            Assert.Equal(RentalStatus.Completed, rental.Status);
            Assert.Equal(new DateTime(2026, 3, day), rental.Period.EndDate);
        }
    }

    [Fact]
    public void A_return_the_day_before_the_start_is_refused_whatever_its_hour()
    {
        foreach (var sent in FormsOf(1))
        {
            var rental = ARental();

            var refused = Assert.Throws<InvalidDomainOperationException>(() => rental.ProcessReturn(sent, today: new DateTime(2026, 3, 1)));

            Assert.Equal("Return date cannot be before the rental start date", refused.Message);
            Assert.Equal(RentalStatus.Active, rental.Status);
        }
    }
}
