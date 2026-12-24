using MotorcycleRental.Application.DTOs.Rental;
using MotorcycleRental.Application.Validators;
using MotorcycleRental.Domain.Enums;

namespace MotorcycleRental.UnitTests.Application;

public class CreateRentalRequestValidatorTests
{
    [Fact]
    public void A_request_to_rent_needs_no_start_date()
    {
        var request = new CreateRentalRequest(Guid.NewGuid(), Guid.NewGuid(), RentalPlan.Days7);

        var result = new CreateRentalRequestValidator().Validate(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void The_driver_the_motorcycle_and_a_known_plan_are_required()
    {
        var validator = new CreateRentalRequestValidator();
        var valid = new CreateRentalRequest(Guid.NewGuid(), Guid.NewGuid(), RentalPlan.Days7);
        IEnumerable<string> Errors(CreateRentalRequest request) => validator.Validate(request).Errors.Select(e => e.ErrorMessage);

        Assert.Equal(["Driver ID is required"], Errors(valid with { DriverId = null }));
        Assert.Equal(["Motorcycle ID is required"], Errors(valid with { MotorcycleId = null }));
        Assert.Equal(["Plan is required: Days7, Days15, Days30, Days45 or Days50"], Errors(valid with { Plan = null }));
        Assert.Equal(["Invalid rental plan"], Errors(valid with { Plan = (RentalPlan)10 }));
    }

    [Fact]
    public void An_id_of_zeros_is_not_the_id_of_anything_and_is_not_called_missing()
    {
        var request = new CreateRentalRequest(Guid.Empty, Guid.Empty, RentalPlan.Days7);

        Assert.Equal(["Driver ID cannot be all zeros", "Motorcycle ID cannot be all zeros"],
            new CreateRentalRequestValidator().Validate(request).Errors.Select(e => e.ErrorMessage));
    }
}
