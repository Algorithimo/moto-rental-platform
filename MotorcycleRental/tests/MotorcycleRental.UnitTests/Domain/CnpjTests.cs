using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.Domain.ValueObjects;

namespace MotorcycleRental.UnitTests.Domain;

public class CnpjTests
{
    [Theory]
    [InlineData("12345678000195")]
    [InlineData("12.345.678/0001-95")]
    public void Fourteen_digits_are_accepted_and_punctuation_is_removed(string value)
    {
        Assert.Equal("12345678000195", new CNPJ(value).Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("1234567800019")]
    [InlineData("123456780001955")]
    [InlineData("11111111111111")]
    public void Empty_wrong_length_and_one_repeated_digit_are_refused(string value)
    {
        var error = Assert.Throws<BusinessRuleException>(() => new CNPJ(value));

        Assert.Equal("CNPJ_INVALID", error.Code);
    }

    [Fact]
    public void It_is_shown_with_its_punctuation()
    {
        Assert.Equal("12.345.678/0001-95", new CNPJ("12345678000195").Formatted());
    }
}
