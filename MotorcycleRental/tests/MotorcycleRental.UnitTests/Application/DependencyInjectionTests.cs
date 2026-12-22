using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.Application;
using MotorcycleRental.Application.DTOs.Driver;
using MotorcycleRental.Application.DTOs.Motorcycle;
using MotorcycleRental.Application.DTOs.Rental;

namespace MotorcycleRental.UnitTests.Application;

public class DependencyInjectionTests
{
    [Fact]
    public void The_application_registers_the_system_clock()
    {
        using var provider = new ServiceCollection().AddApplication().BuildServiceProvider();

        Assert.Same(TimeProvider.System, provider.GetRequiredService<TimeProvider>());
    }

    [Fact]
    public void A_clock_registered_before_is_kept()
    {
        var mine = new Support.FixedClock(DateTimeOffset.UnixEpoch);

        using var provider = new ServiceCollection().AddSingleton<TimeProvider>(mine).AddApplication().BuildServiceProvider();

        Assert.Same(mine, provider.GetRequiredService<TimeProvider>());
    }

    [Fact]
    public void The_request_validators_resolve()
    {
        using var provider = new ServiceCollection().AddApplication().BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IValidator<CreateMotorcycleRequest>>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IValidator<CreateDriverRequest>>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IValidator<CreateRentalRequest>>());
    }
}
