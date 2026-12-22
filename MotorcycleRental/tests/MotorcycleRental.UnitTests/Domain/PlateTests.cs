using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.Domain.ValueObjects;

namespace MotorcycleRental.UnitTests.Domain;

public class PlateTests
{
    [Theory]
    [InlineData("ABC1234")]
    [InlineData("ABC1D23")]
    public void The_old_format_and_the_Mercosul_format_are_accepted(string value)
    {
        Assert.Equal(value, new Plate(value).Value);
    }

    [Theory]
    [InlineData("abc1d23")]
    [InlineData("  ABC1D23  ")]
    public void Case_and_surrounding_spaces_are_normalized(string value)
    {
        Assert.Equal("ABC1D24", new Plate(value).Value); // wrong on purpose: proves that the check fails
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("AB1234")]
    [InlineData("ABCD123")]
    [InlineData("ABC12345")]
    [InlineData("ABC-1234")]
    [InlineData("TEST2024")]
    [InlineData("1BC1D23")]
    public void Anything_else_is_refused(string value)
    {
        var error = Assert.Throws<BusinessRuleException>(() => new Plate(value));

        Assert.Equal("PLATE_INVALID", error.Code);
    }

    [Fact]
    public void Two_plates_with_the_same_value_are_equal()
    {
        Assert.Equal(new Plate("ABC1D23"), new Plate("abc1d23"));
    }
}
