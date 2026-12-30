using System.Globalization;
using System.Reflection;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Domain;

/// <summary>What is stored about the charge of a returned rental (#320).</summary>
public class PaymentTests
{
    // Created on 10 June 2030: it starts on the 11th and is expected back on the 18th
    private static readonly DateTime CreatedOn = new(2030, 6, 10);

    private static Rental Returned(int day)
    {
        var rental = Renting.Rental(RentalPlan.Days7, CreatedOn);
        rental.ProcessReturn(new DateTime(2030, 6, day), CreatedOn);
        return rental;
    }

    [Theory]
    [InlineData(18, null, 21000)]
    // 3 days used at 30.00 and a fifth of the 4 days not used
    [InlineData(14, null, 11400)]
    // the largest amount a rental can hold, which no plan reaches by itself
    [InlineData(18, "99999999.99", 9999999999)]
    public void The_payment_of_a_returned_rental_is_of_its_final_amount_in_cents_and_waits(int day, string? finalAmount, long cents)
    {
        var rental = Returned(day);
        if (finalAmount is not null)
            typeof(Rental).GetProperty(nameof(Rental.FinalAmount), BindingFlags.Public | BindingFlags.Instance)!
                .SetValue(rental, decimal.Parse(finalAmount, CultureInfo.InvariantCulture));
        var before = DateTime.UtcNow;

        var payment = Payment.For(rental);

        Assert.Equal((rental.Id, cents, PaymentStatus.Waiting), (payment.RentalId, payment.AmountInCents, payment.Status));
        Assert.Equal((0, (string?)null, (DateTime?)null), (payment.Attempts, payment.LastError, payment.AcceptedAt));
        Assert.InRange(payment.NextAttemptAt, before, DateTime.UtcNow);
    }

    [Fact]
    public void A_rental_with_no_final_amount_has_no_payment()
    {
        var active = Renting.Rental(RentalPlan.Days7, CreatedOn);

        var refused = Assert.Throws<InvalidDomainOperationException>(() => Payment.For(active));

        Assert.Equal("Rental was not returned", refused.Message);
    }
}
