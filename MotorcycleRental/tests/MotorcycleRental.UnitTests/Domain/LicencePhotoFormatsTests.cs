using MotorcycleRental.Domain.ValueObjects;

namespace MotorcycleRental.UnitTests.Domain;

/// <summary>The formats accepted for the licence photo, stated once and with no storage (#164).</summary>
public class LicencePhotoFormatsTests
{
    [Theory]
    [InlineData("photo.png")]
    [InlineData("photo.PNG")]
    [InlineData("photo.bmp")]
    [InlineData("photo.BMP")]
    [InlineData("photo.jpg.png")]
    [InlineData("../../photo.png")]
    public void PNG_and_BMP_are_accepted_formats(string fileName) => Assert.True(LicencePhotoFormats.Accept(fileName));

    [Theory]
    [InlineData("photo.gif")]
    [InlineData("photo.png.jpg")]
    [InlineData("photo.png ")]
    [InlineData("photo.")]
    [InlineData("photo")]
    [InlineData("png")]
    [InlineData("")]
    public void Other_formats_are_refused(string fileName) => Assert.False(LicencePhotoFormats.Accept(fileName));

    [Fact]
    public void The_refusal_names_the_accepted_formats()
    {
        Assert.Equal("Invalid image format. Only PNG and BMP are allowed", LicencePhotoFormats.Refusal);
    }
}
