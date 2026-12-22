using MotorcycleRental.Application.DTOs.Rental;
using MotorcycleRental.Application.Validators;

namespace MotorcycleRental.UnitTests.Application;

public class ReturnRequestValidatorTests
{
    [Fact]
    public void The_return_date_is_required_to_return()
    {
        var validator = new ProcessReturnRequestValidator();

        Assert.Equal(["Return date is required"], validator.Validate(new ProcessReturnRequest(null)).Errors.Select(e => e.ErrorMessage));
        Assert.True(validator.Validate(new ProcessReturnRequest(new DateTime(2030, 6, 20))).IsValid);
    }

    [Fact]
    public void The_return_date_is_required_to_simulate_a_return()
    {
        var validator = new SimulateReturnRequestValidator();

        Assert.Equal(["Return date is required"], validator.Validate(new SimulateReturnRequest(null)).Errors.Select(e => e.ErrorMessage));
        Assert.True(validator.Validate(new SimulateReturnRequest(new DateTime(2030, 6, 20))).IsValid);
    }
}
