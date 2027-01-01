using Microsoft.Extensions.Logging.Abstractions;
using MotorcycleRental.Application.DTOs.Driver;
using MotorcycleRental.Application.Services;
using MotorcycleRental.Application.Validators;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>
/// The name under which a licence photo is stored is made by the server (#158); the name sent by the client is read
/// only for its extension, so it can neither leave the folder of the driver nor appear in the address.
/// </summary>
public class LicencePhotoNameTests : IDisposable
{
    private static readonly FixedClock Today = FixedClock.On(2030, 6, 10);

    private readonly FakeUnitOfWork _unitOfWork = new();

    public void Dispose() => _unitOfWork.Dispose();
    private readonly RecordingStorage _storage = new();
    private readonly Driver _driver;
    private readonly DriverService _service;

    public LicencePhotoNameTests()
    {
        _driver = new Driver(Renting.Person.Subject, "Driver One", "12345678000195", new DateTime(1990, 5, 15), "12345678901", CNHType.A, new DateTime(2030, 6, 10));
        _unitOfWork.Drivers.Items.Add(_driver);
        _service = new DriverService(_unitOfWork, _storage, new CreateDriverRequestValidator(Today), NullLogger<DriverService>.Instance, Today);
    }

    private Task<MotorcycleRental.Application.DTOs.Common.ApiResponse<DriverResponse>> SendPhotoAsync(string fileName, byte[]? content = null) =>
        _service.UpdateCNHImageAsync(_driver.Id, new UpdateDriverCNHImageRequest
        {
            ImageStream = new MemoryStream(content ?? (fileName.EndsWith("bmp", StringComparison.OrdinalIgnoreCase) ? Photos.Bmp : Photos.Png)),
            FileName = fileName
        }, Renting.Person);

    /// <summary>True when the name, read as a path under any folder, stays inside the folder of the driver.</summary>
    private bool IsInsideTheFolderOfTheDriver(string storedName)
    {
        var root = Path.Combine(Path.GetTempPath(), "storage-root");
        var folderOfTheDriver = Path.GetFullPath(Path.Combine(root, "cnh", _driver.Id.ToString())) + Path.DirectorySeparatorChar;
        return Path.GetFullPath(Path.Combine(root, storedName)).StartsWith(folderOfTheDriver, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_photo_named_with_parent_folders_is_stored_inside_the_folder_of_its_driver()
    {
        var response = await SendPhotoAsync("../../../../x.png");

        Assert.True(response.Success, string.Join("; ", response.Errors));
        var storedName = Assert.Single(_storage.Uploaded);
        Assert.True(IsInsideTheFolderOfTheDriver(storedName), $"stored as {storedName}");
        Assert.DoesNotContain("..", storedName);
        Assert.DoesNotContain("..", _driver.CNHImageUrl);
    }

    [Fact]
    public async Task A_photo_is_stored_under_a_name_the_server_made_with_the_extension_sent()
    {
        var response = await SendPhotoAsync("cnh.png");

        Assert.True(response.Success, string.Join("; ", response.Errors));
        var storedName = Assert.Single(_storage.Uploaded);
        Assert.StartsWith($"cnh/{_driver.Id}/", storedName);
        Assert.EndsWith(".png", storedName);
        var madeName = Path.GetFileNameWithoutExtension(storedName);
        Assert.True(Guid.TryParseExact(madeName, "N", out _), $"stored as {storedName}");
        Assert.DoesNotContain("cnh.png", storedName);
        Assert.Equal(storedName, _driver.CNHImageUrl);
        Assert.Equal($"/api/drivers/{_driver.Id}/cnh-image", response.Data!.CNHImageUrl);
    }

    [Theory]
    [InlineData("/tmp/x.png")]
    [InlineData(@"C:\x.png")]
    [InlineData(@"..\..\x.bmp")]
    [InlineData(@"..\..\..\..\..\Windows\x.png")]
    public async Task A_photo_named_with_an_absolute_path_or_backslashes_is_stored_inside_the_folder_of_its_driver(string sentName)
    {
        var response = await SendPhotoAsync(sentName);

        Assert.True(response.Success, string.Join("; ", response.Errors));
        var storedName = Assert.Single(_storage.Uploaded);
        Assert.True(IsInsideTheFolderOfTheDriver(storedName), $"stored as {storedName}");
        Assert.Matches($"^cnh/{_driver.Id}/[0-9a-f]{{32}}\\.(png|bmp)$", storedName);
    }

    [Theory]
    [InlineData("cnh.bmp")]
    [InlineData("CNH.BMP")]
    public async Task A_BMP_photo_is_accepted_in_any_letter_case(string sentName)
    {
        var response = await SendPhotoAsync(sentName);

        Assert.True(response.Success, string.Join("; ", response.Errors));
        Assert.EndsWith(".bmp", Assert.Single(_storage.Uploaded), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("cnh.gif")]
    [InlineData("cnh")]
    [InlineData("../../cnh")]
    public async Task A_photo_of_another_format_or_with_no_extension_is_refused_and_nothing_is_stored(string sentName)
    {
        var response = await SendPhotoAsync(sentName);

        Assert.False(response.Success);
        Assert.Equal(["Invalid image format. Only PNG, BMP and JPEG are allowed"], response.Errors);
        Assert.Empty(_storage.Uploaded);
        Assert.Null(_driver.CNHImageUrl);
    }

    [Theory]
    [InlineData("cnh.png", "image/png")]
    [InlineData("cnh.bmp", "image/bmp")]
    [InlineData("cnh.jpg", "image/jpeg")]
    [InlineData("CNH.JPEG", "image/jpeg")]
    public async Task A_photo_is_stored_whole_with_the_media_type_of_its_format(string sentName, string mediaType)
    {
        var content = mediaType switch { "image/png" => Photos.Png, "image/bmp" => Photos.Bmp, _ => Photos.Jpeg };

        var response = await SendPhotoAsync(sentName, content);

        Assert.True(response.Success, string.Join("; ", response.Errors));
        var stored = Assert.Single(_storage.Stored);
        Assert.Equal(mediaType, stored.ContentType);
        Assert.Equal(content, stored.Content);
    }

    [Fact]
    public async Task A_content_that_is_not_of_the_format_of_the_name_is_refused_and_nothing_is_stored()
    {
        foreach (var content in new[] { "only text, and nothing of a photo"u8.ToArray(), Photos.Jpeg, Photos.Png[..3], [] })
        {
            var response = await SendPhotoAsync("cnh.png", content);

            Assert.Equal(["Invalid image format. Only PNG, BMP and JPEG are allowed"], response.Errors);
        }

        Assert.Empty(_storage.Uploaded);
        Assert.Null(_driver.CNHImageUrl);
    }
}
