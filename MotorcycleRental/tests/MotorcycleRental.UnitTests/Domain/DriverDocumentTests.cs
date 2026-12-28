using MotorcycleRental.Application.DTOs.Driver;
using MotorcycleRental.Application.Validators;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.Domain.ValueObjects;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Domain;

/// <summary>The validator of the sign-up and the value object give one verdict for each number typed (#208).</summary>
public class DriverDocumentTests
{
    [Theory]
    [InlineData("12345678000195", true)]
    [InlineData("12.345.678/0001-95", true)]
    [InlineData(" 12345678000195 ", true)]
    [InlineData("1234567800019", false)]
    [InlineData("123456780001955", false)]
    [InlineData("11.111.111/1111-11", false)]
    [InlineData("\u0661\u0662\u0663\u0664\u0665\u0666\u0667\u0668\u0660\u0660\u0660\u0661\u0669\u0665", false)]
    [InlineData("\uFF11\uFF12\uFF13\uFF14\uFF15\uFF16\uFF17\uFF18\uFF10\uFF10\uFF10\uFF11\uFF19\uFF15", false)]
    [InlineData("1234567800019\u0665", false)]
    [InlineData("12345678000195\u0665", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    public void The_request_and_the_company_number_give_the_same_verdict(string typed, bool accepted)
    {
        Assert.Equal(accepted, RequestAccepts(nameof(CreateDriverRequest.CNPJ), cnpj: typed));
        Assert.Equal(accepted, ValueObjectAccepts(() => new CNPJ(typed)));
    }

    [Theory]
    [InlineData("12345678901", true)]
    [InlineData("123.456.789-01", true)]
    [InlineData(" 12345678901 ", true)]
    [InlineData("1234567890", false)]
    [InlineData("123456789012", false)]
    [InlineData("\u0661\u0662\u0663\u0664\u0665\u0666\u0667\u0668\u0669\u0660\u0661", false)]
    [InlineData("\uFF11\uFF12\uFF13\uFF14\uFF15\uFF16\uFF17\uFF18\uFF19\uFF10\uFF11", false)]
    [InlineData("1234567890\u0661", false)]
    [InlineData("12345678901\u0661", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    public void The_request_and_the_licence_number_give_the_same_verdict(string typed, bool accepted)
    {
        Assert.Equal(accepted, RequestAccepts(nameof(CreateDriverRequest.CNHNumber), cnh: typed));
        Assert.Equal(accepted, ValueObjectAccepts(() => new CNH(typed)));
    }

    private static bool RequestAccepts(string field, string cnpj = "12345678000195", string cnh = "12345678901")
    {
        var request = new CreateDriverRequest("DRV-001", "Driver One", cnpj, new DateTime(1990, 5, 15), cnh, CNHType.A);
        var answer = new CreateDriverRequestValidator(FixedClock.On(2030, 6, 10)).Validate(request);
        return answer.Errors.All(e => e.PropertyName != field);
    }

    private static bool ValueObjectAccepts(Func<object> create)
    {
        try
        {
            create();
            return true;
        }
        catch (BusinessRuleException)
        {
            return false;
        }
    }
}
