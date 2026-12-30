using System.Buffers.Binary;
using MotorcycleRental.Domain.ValueObjects;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Domain;

/// <summary>The formats accepted for the licence photo, told by the name and by the content (#24), stated once and with no storage (#164).</summary>
public class LicencePhotoFormatsTests
{
    private static byte[] ContentOf(string format) => format switch
    {
        "PNG" => Photos.Png,
        "BMP" => Photos.Bmp,
        _ => Photos.Jpeg,
    };

    [Theory]
    [InlineData("photo.png", "PNG")]
    [InlineData("photo.PNG", "PNG")]
    [InlineData("photo.bmp", "BMP")]
    [InlineData("photo.BMP", "BMP")]
    [InlineData("photo.jpg", "JPEG")]
    [InlineData("photo.JPG", "JPEG")]
    [InlineData("photo.jpeg", "JPEG")]
    [InlineData("photo.Jpeg", "JPEG")]
    [InlineData("photo.jpg.png", "PNG")]
    [InlineData("../../photo.png", "PNG")]
    public void A_name_and_a_content_of_the_same_format_are_accepted(string fileName, string format) =>
        Assert.True(LicencePhotoFormats.Accept(fileName, ContentOf(format)));

    [Theory]
    [InlineData("photo.gif")]
    [InlineData("photo.png.gif")]
    [InlineData("photo.png ")]
    [InlineData("photo.")]
    [InlineData("photo")]
    [InlineData("png")]
    [InlineData("")]
    public void A_name_of_another_format_is_refused_whatever_the_content(string fileName) =>
        Assert.False(LicencePhotoFormats.Accept(fileName, Photos.Png));

    [Theory]
    [InlineData("photo.png", "BMP")]
    [InlineData("photo.png", "JPEG")]
    [InlineData("photo.bmp", "PNG")]
    [InlineData("photo.bmp", "JPEG")]
    [InlineData("photo.jpg", "PNG")]
    [InlineData("photo.jpeg", "BMP")]
    public void A_content_of_another_accepted_format_is_refused(string fileName, string format) =>
        Assert.False(LicencePhotoFormats.Accept(fileName, ContentOf(format)));

    [Theory]
    [InlineData("photo.png", 7)]
    [InlineData("photo.bmp", 17)]
    [InlineData("photo.jpg", 2)]
    [InlineData("photo.png", 0)]
    [InlineData("photo.bmp", 0)]
    [InlineData("photo.jpg", 0)]
    public void A_content_shorter_than_the_signature_is_refused(string fileName, int length)
    {
        var whole = ContentOf(Path.GetExtension(fileName) switch { ".png" => "PNG", ".bmp" => "BMP", _ => "JPEG" });

        Assert.False(LicencePhotoFormats.Accept(fileName, whole.AsSpan(0, length)));
        Assert.True(LicencePhotoFormats.Accept(fileName, whole.AsSpan(0, LicencePhotoFormats.SignatureBytes)));
    }

    [Theory]
    [InlineData(12, true)]
    [InlineData(40, true)]
    [InlineData(52, true)]
    [InlineData(56, true)]
    [InlineData(64, true)]
    [InlineData(108, true)]
    [InlineData(124, true)]
    [InlineData(0, false)]
    [InlineData(41, false)]
    public void A_BMP_has_a_header_of_a_size_that_exists(int size, bool accepted)
    {
        var content = Photos.Bmp;
        BinaryPrimitives.WriteInt32LittleEndian(content.AsSpan(14), size);

        Assert.Equal(accepted, LicencePhotoFormats.Accept("photo.bmp", content));
    }

    [Fact]
    public void A_text_that_starts_with_the_letters_of_a_BMP_is_refused() =>
        Assert.False(LicencePhotoFormats.Accept("photo.bmp", "BMW is the first word of this text"u8));

    [Theory]
    [InlineData("photo.png", "image/png")]
    [InlineData("photo.BMP", "image/bmp")]
    [InlineData("photo.jpg", "image/jpeg")]
    [InlineData("photo.jpeg", "image/jpeg")]
    public void The_media_type_comes_from_the_format(string fileName, string mediaType) =>
        Assert.Equal(mediaType, LicencePhotoFormats.MediaTypeOf(fileName));

    [Fact]
    public void The_refusal_names_the_accepted_formats()
    {
        Assert.Equal("Invalid image format. Only PNG, BMP and JPEG are allowed", LicencePhotoFormats.Refusal);
    }
}
