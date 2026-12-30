using MotorcycleRental.Application.Common;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>Who asks for something (#29).</summary>
public class CallerTests
{
    /// <summary>
    /// A search by a person who is null finds the drivers stored before there was a sign-in, which have none, and would
    /// act in their name.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void A_caller_with_no_person_cannot_be_made(string? subject)
    {
        Assert.Throws<ArgumentException>(() => new Caller(subject!, IsAdministrator: false));
        Assert.Throws<ArgumentException>(() => new Caller(subject!, IsAdministrator: true));
    }
}
