using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using MotorcycleRental.Application.DTOs.Rental;
using MotorcycleRental.Application.Services;
using MotorcycleRental.Application.Validators;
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
        var messageOf = MessagesOf(RentalPlan.Days7);

        Assert.Equal("Early return detected. A penalty of R$ 18.00 will be applied.", await messageOf(15));
        Assert.Equal("Return on expected date. No additional charges.", await messageOf(18));
        Assert.Equal("Late return detected. An additional fee of R$ 100.00 will be applied.", await messageOf(20));
    }

    [Theory]
    [InlineData(RentalPlan.Days30)]
    [InlineData(RentalPlan.Days45)]
    [InlineData(RentalPlan.Days50)]
    public async Task An_early_return_with_no_penalty_is_told_as_early(RentalPlan plan)
    {
        var messageOf = MessagesOf(plan);
        const string early = "Early return detected. No penalty will be applied; the days used are charged.";

        Assert.Equal(early, await messageOf(11));
        // the day before the expected end
        Assert.Equal(early, await messageOf(11 + (int)plan - 1));
    }

    [Theory]
    [InlineData(RentalPlan.Days30)]
    [InlineData(RentalPlan.Days45)]
    [InlineData(RentalPlan.Days50)]
    public async Task On_a_plan_with_no_penalty_the_expected_day_and_a_late_day_are_told_as_before(RentalPlan plan)
    {
        var messageOf = MessagesOf(plan);

        Assert.Equal("Return on expected date. No additional charges.", await messageOf(11 + (int)plan));
        Assert.Equal("Late return detected. An additional fee of R$ 50.00 will be applied.", await messageOf(11 + (int)plan + 1));
    }

    [Fact]
    public async Task A_first_day_return_on_the_7_day_plan_is_told_with_its_penalty() =>
        Assert.Equal("Early return detected. A penalty of R$ 36.00 will be applied.", await MessagesOf(RentalPlan.Days7)(11));

    /// <summary>The sentence of a return on a day of June 2030, for a rental that starts on the 11th.</summary>
    private static Func<int, Task<string?>> MessagesOf(RentalPlan plan)
    {
        var unitOfWork = new FakeUnitOfWork();
        var rental = Renting.Rental(plan, new DateTime(2030, 6, 10));
        unitOfWork.Rentals.Items.Add(rental);
        var service = new RentalService(unitOfWork, new CreateRentalRequestValidator(), new SimulateReturnRequestValidator(),
            new ProcessReturnRequestValidator(), new PageRequestValidator(), NullLogger<RentalService>.Instance, FixedClock.On(2030, 6, 10));

        // a day past the end of June goes on into July
        return async day => (await service.SimulateReturnAsync(
            rental.Id, new SimulateReturnRequest(new DateTime(2030, 6, 1).AddDays(day - 1)), Renting.Person)).Data!.Message;
    }
}
