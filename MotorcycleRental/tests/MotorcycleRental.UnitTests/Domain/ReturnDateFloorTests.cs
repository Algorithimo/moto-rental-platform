using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Domain;

/// <summary>
/// A return is dated on the day it is registered or later. The rental of 7 days is created on 10 June 2030, starts on
/// the 11th and is expected back on the 18th.
/// </summary>
public class ReturnDateFloorTests
{
    private const string BeforeToday = "Return date cannot be before today. Send today's date or a later one";

    private static Rental ARental() => Renting.Rental(RentalPlan.Days7, createdOn: new DateTime(2030, 6, 10));

    private static DateTime June(int day) => new(2030, 6, day);

    [Theory]
    [InlineData(21, 17)]
    [InlineData(21, 18)]
    [InlineData(21, 20)]
    [InlineData(21, 11)]
    [InlineData(15, 14)]
    public void A_return_dated_before_the_day_it_is_registered_is_refused_and_nothing_is_recorded(int today, int declared)
    {
        var rental = ARental();

        var refused = Assert.Throws<InvalidDomainOperationException>(() => rental.ProcessReturn(June(declared), June(today)));

        Assert.Equal(BeforeToday, refused.Message);
        Assert.Equal(RentalStatus.Active, rental.Status);
        Assert.Null(rental.ReturnDate);
        Assert.Null(rental.FinalAmount);
        Assert.Equal(default, rental.Period.EndDate);
    }

    [Theory]
    [InlineData(21, 21, 0, 150, 360)]
    [InlineData(21, 22, 0, 200, 410)]
    [InlineData(15, 15, 18, 0, 138)]
    [InlineData(10, 11, 42, 0, 42)]
    [InlineData(10, 20, 0, 100, 310)]
    public void A_return_dated_on_the_day_it_is_registered_or_later_is_charged_by_its_date(
        int today, int declared, int penalty, int additional, int final)
    {
        var rental = ARental();

        rental.ProcessReturn(June(declared), June(today));

        Assert.Equal(RentalStatus.Completed, rental.Status);
        Assert.Equal((penalty, additional, final), (rental.PenaltyAmount, rental.AdditionalAmount, rental.FinalAmount));
        Assert.Equal(June(declared), rental.ReturnDate);
    }

    [Theory]
    [InlineData(21, 10)]
    [InlineData(10, 10)]
    [InlineData(10, 9)]
    public void A_return_before_the_start_is_told_about_the_start_even_when_it_is_before_today(int today, int declared)
    {
        var rental = ARental();

        var refused = Assert.Throws<InvalidDomainOperationException>(() => rental.ProcessReturn(June(declared), June(today)));

        Assert.Equal("Return date cannot be before the rental start date", refused.Message);
        Assert.Equal(RentalStatus.Active, rental.Status);
    }
}
