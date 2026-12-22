using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Exceptions;

namespace MotorcycleRental.UnitTests.Domain;

public class MotorcycleTests
{
    private static Motorcycle OfYear(int year) => new("MOTO-001", year, "Model A", "ABC1D23", today: new DateTime(2030, 6, 10));

    [Theory]
    [InlineData(1900)]
    [InlineData(2031)]
    public void A_year_from_1900_to_next_year_is_accepted(int year)
    {
        Assert.Equal(year, OfYear(year).Year);
    }

    [Theory]
    [InlineData(1899)]
    [InlineData(2032)]
    public void A_year_before_1900_or_after_next_year_is_refused(int year)
    {
        var error = Assert.Throws<BusinessRuleException>(() => OfYear(year));

        Assert.Equal("MOTORCYCLE_INVALID", error.Code);
        Assert.Equal("Year must be between 1900 and 2031", error.Message);
    }
}
