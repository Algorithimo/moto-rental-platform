using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.Domain.ValueObjects;

namespace MotorcycleRental.UnitTests.Domain;

public class CnhTests
{
    [Theory]
    [InlineData("12345678901")]
    [InlineData("123.456.789-01")]
    [InlineData(" 12345678901 ")]
    public void Eleven_digits_are_accepted_and_other_characters_are_removed(string value)
    {
        Assert.Equal("12345678901", new CNH(value).Number);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("1234567890")]
    [InlineData("123456789012")]
    public void Empty_and_wrong_length_are_refused(string value)
    {
        var error = Assert.Throws<BusinessRuleException>(() => new CNH(value));

        Assert.Equal("CNH_INVALID", error.Code);
    }
}
