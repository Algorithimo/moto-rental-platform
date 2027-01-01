using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using MotorcycleRental.Application.Common;
using MotorcycleRental.Application.DTOs.Driver;
using MotorcycleRental.Application.DTOs.Motorcycle;
using MotorcycleRental.Application.DTOs.Rental;
using MotorcycleRental.Application.Services;
using MotorcycleRental.Application.Validators;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>
/// The day of the business is the day of Brasilia, wherever the machine runs. Every test fixes the instant and the
/// time zone of the machine, so none depends on the machine that runs it.
/// </summary>
public class BusinessDayTests
{
    private const string Brasilia = "America/Sao_Paulo";

    /// <summary>The clock of the platform at an instant, on a machine in a time zone.</summary>
    private static BusinessClock At(string instant, string machine = "Etc/UTC", string business = Brasilia) => new(
        new FixedClock(DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture), TimeZoneInfo.FindSystemTimeZoneById(machine)),
        TimeZoneInfo.FindSystemTimeZoneById(business));

    private static RentalService RentalsOf(FakeUnitOfWork unitOfWork, TimeProvider clock) => new(unitOfWork,
        new CreateRentalRequestValidator(), new SimulateReturnRequestValidator(), new ProcessReturnRequestValidator(),
        new PageRequestValidator(), NullLogger<RentalService>.Instance, clock);

    private static async Task<RentalResponse> RentAsync(TimeProvider clock)
    {
        var unitOfWork = new FakeUnitOfWork();
        var driver = Renting.Driver();
        var motorcycle = Renting.Motorcycle();
        unitOfWork.Drivers.Items.Add(driver);
        unitOfWork.Motorcycles.Items.Add(motorcycle);
        var service = RentalsOf(unitOfWork, clock);

        var response = await service.CreateAsync(new CreateRentalRequest(motorcycle.Id, RentalPlan.Days7), Renting.Person);

        Assert.True(response.Success, string.Join("; ", response.Errors));
        return response.Data!;
    }

    [Fact]
    public async Task A_rental_created_at_21_30_of_Brasilia_on_a_machine_in_UTC_starts_on_the_next_day_of_Brasilia()
    {
        var rental = await RentAsync(At("2026-12-25T00:30:00Z"));

        Assert.Equal(new DateTime(2026, 12, 25), rental.StartDate);
        Assert.Equal(new DateTime(2027, 1, 1), rental.ExpectedEndDate);
    }

    [Theory]
    [InlineData(Brasilia, 25)]
    [InlineData("Asia/Tokyo", 26)]
    public async Task The_plans_say_the_dates_of_a_rental_made_today_in_the_zone_of_the_business(string business, int start)
    {
        var plans = await RentalsOf(new FakeUnitOfWork(), At("2026-12-25T00:30:00Z", business: business)).GetPlansAsync();

        var week = plans.Data!.Single(p => p.Plan == RentalPlan.Days7);
        Assert.Equal((new DateTime(2026, 12, start), new DateTime(2026, 12, start).AddDays(7)), (week.StartDate, week.ExpectedEndDate));
    }

    [Fact]
    public void At_20_59_and_at_21_01_of_Brasilia_a_machine_in_UTC_is_on_the_same_business_day()
    {
        Assert.Equal(new DateTime(2026, 12, 24), At("2026-12-24T23:59:00Z").Today());
        Assert.Equal(new DateTime(2026, 12, 24), At("2026-12-25T00:01:00Z").Today());
    }

    [Theory]
    [InlineData("Etc/UTC")]
    [InlineData(Brasilia)]
    [InlineData("Asia/Tokyo")]
    public async Task The_start_of_a_rental_does_not_depend_on_the_time_zone_of_the_machine(string machine)
    {
        foreach (var (instant, start) in new[]
        {
            ("2026-12-24T14:59:00Z", 25), ("2026-12-24T15:01:00Z", 25), // midnight of Tokyo
            ("2026-12-24T23:59:00Z", 25), ("2026-12-25T00:01:00Z", 25), // midnight of UTC
            ("2026-12-25T02:30:00Z", 25), ("2026-12-25T03:01:00Z", 26)  // 23:30 and 00:01 of Brasilia
        })
        {
            Assert.Equal(new DateTime(2026, 12, start), (await RentAsync(At(instant, machine))).StartDate);
        }
    }

    [Fact]
    public void The_day_changes_at_midnight_of_Brasilia_and_only_there()
    {
        var threeInTheMorningUtc = DateTimeOffset.Parse("2026-12-25T03:00:00Z", CultureInfo.InvariantCulture);

        for (var minute = -24 * 60; minute < 24 * 60; minute++)
        {
            var instant = threeInTheMorningUtc.AddMinutes(minute).ToString("O");
            Assert.True(At(instant).Today() == new DateTime(2026, 12, minute < 0 ? 24 : 25), instant);
        }
    }

    [Fact]
    public async Task A_driver_can_sign_up_from_the_midnight_of_Brasilia_of_the_18th_birthday()
    {
        Assert.False(await SignsUpAsync(new DateTime(2008, 12, 25), At("2026-12-25T02:50:00Z")));
        Assert.True(await SignsUpAsync(new DateTime(2008, 12, 25), At("2026-12-25T03:10:00Z")));
    }

    [Fact]
    public async Task The_limit_of_100_years_of_a_birth_date_moves_at_the_midnight_of_Brasilia()
    {
        Assert.True(await SignsUpAsync(new DateTime(1926, 12, 24), At("2026-12-25T02:50:00Z")));
        Assert.False(await SignsUpAsync(new DateTime(1926, 12, 24), At("2026-12-25T03:10:00Z")));
    }

    [Fact]
    public async Task The_year_accepted_for_a_motorcycle_moves_at_the_midnight_of_Brasilia_of_the_new_year()
    {
        Assert.False(await RegistersAsync(2028, At("2027-01-01T02:50:00Z")));
        Assert.True(await RegistersAsync(2028, At("2027-01-01T03:10:00Z")));
    }

    /// <summary>In Lisbon the clocks went forward at 01:00 of 29 March 2026 and back at 02:00 of 25 October 2026.</summary>
    [Theory]
    [InlineData("2026-03-28T23:59:00Z", "2026-03-28")]
    [InlineData("2026-03-29T00:00:00Z", "2026-03-29")]
    [InlineData("2026-03-29T22:59:00Z", "2026-03-29")]
    [InlineData("2026-03-29T23:00:00Z", "2026-03-30")]
    [InlineData("2026-10-24T22:59:00Z", "2026-10-24")]
    [InlineData("2026-10-24T23:00:00Z", "2026-10-25")]
    [InlineData("2026-10-25T23:59:00Z", "2026-10-25")]
    [InlineData("2026-10-26T00:00:00Z", "2026-10-26")]
    public void In_a_zone_with_daylight_saving_the_day_is_the_one_of_its_calendar_on_the_nights_of_a_change(string instant, string day)
    {
        Assert.Equal(DateTime.Parse(day, CultureInfo.InvariantCulture), At(instant, business: "Europe/Lisbon").Today());
    }

    [Fact]
    public void The_instants_the_timestamps_and_the_timers_are_the_ones_of_the_machine()
    {
        var machine = new InstantDelays();
        var clock = new BusinessClock(machine, TimeZoneInfo.FindSystemTimeZoneById(Brasilia));

        clock.CreateTimer(_ => { }, null, TimeSpan.FromHours(1), Timeout.InfiniteTimeSpan).Dispose();

        Assert.Equal([TimeSpan.FromHours(1)], machine.Waits);
        Assert.Equal(DateTimeOffset.Parse("2026-12-25T00:30:00Z", CultureInfo.InvariantCulture), At("2026-12-25T00:30:00Z").GetUtcNow());
        Assert.Equal(TimeSpan.FromSeconds(1), clock.GetElapsedTime(0, machine.TimestampFrequency));
        Assert.InRange(clock.GetTimestamp(), 1, machine.GetTimestamp());
    }

    private static async Task<bool> SignsUpAsync(DateTime birthDate, TimeProvider clock)
    {
        var unitOfWork = new FakeUnitOfWork();
        var service = new DriverService(unitOfWork, new NoStorage(), new CreateDriverRequestValidator(clock), NullLogger<DriverService>.Instance, clock);
        var request = new CreateDriverRequest("Driver One", "12345678000195", birthDate, "12345678901", CNHType.A);

        return (await service.CreateAsync(request, Renting.Person)).Success;
    }

    private static async Task<bool> RegistersAsync(int year, TimeProvider clock)
    {
        var service = new MotorcycleService(new FakeUnitOfWork(), new RunOnce(), new CreateMotorcycleRequestValidator(clock),
            new UpdateMotorcyclePlateRequestValidator(), new PageRequestValidator(), NullLogger<MotorcycleService>.Instance, clock);

        return (await service.CreateAsync(new CreateMotorcycleRequest("MOTO-001", year, "Model A", "ABC1D23"))).Success;
    }
}
