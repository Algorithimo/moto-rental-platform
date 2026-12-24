using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using MotorcycleRental.Application.DTOs.Rental;
using MotorcycleRental.Application.Services;
using MotorcycleRental.Application.Validators;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>The amounts in the messages of a simulated return, in the currency of the business (#132, finding 4.7).</summary>
public class ReturnMessageTests
{
    /// <summary>The empty name is the culture of the container, whose currency sign is a placeholder.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("pt-BR")]
    [InlineData("en-US")]
    public async Task An_amount_in_a_message_is_in_reais_whatever_the_language_of_the_machine(string culture)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        var unitOfWork = new FakeUnitOfWork();
        // starts on 11 June and is expected back on the 18th
        var rental = new Rental(Guid.NewGuid(), Guid.NewGuid(), RentalPlan.Days7, new DateTime(2030, 6, 10));
        unitOfWork.Rentals.Items.Add(rental);
        var service = new RentalService(unitOfWork, new CreateRentalRequestValidator(), new SimulateReturnRequestValidator(),
            new ProcessReturnRequestValidator(), NullLogger<RentalService>.Instance, FixedClock.On(2030, 6, 10));

        async Task<string?> MessageOf(int day) =>
            (await service.SimulateReturnAsync(rental.Id, new SimulateReturnRequest(new DateTime(2030, 6, day)))).Data!.Message;

        Assert.Equal("Early return detected. A penalty of R$ 18.00 will be applied.", await MessageOf(15));
        Assert.Equal("Return on expected date. No additional charges.", await MessageOf(18));
        Assert.Equal("Late return detected. An additional fee of R$ 100.00 will be applied.", await MessageOf(20));
    }
}
