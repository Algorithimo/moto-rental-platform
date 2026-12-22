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
}
