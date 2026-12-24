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
public class LicencePhotoNameTests
{
    private static readonly FixedClock Today = FixedClock.On(2030, 6, 10);

    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly RecordingStorage _storage = new();
    private readonly Driver _driver;
    private readonly DriverService _service;

    public LicencePhotoNameTests()
    {
        _driver = new Driver("DRV-001", "Driver One", "12345678000195", new DateTime(1990, 5, 15), "12345678901", CNHType.A, new DateTime(2030, 6, 10));
        _unitOfWork.Drivers.Items.Add(_driver);
        _service = new DriverService(_unitOfWork, _storage, new CreateDriverRequestValidator(Today), NullLogger<DriverService>.Instance, Today);
    }

    private Task<MotorcycleRental.Application.DTOs.Common.ApiResponse<DriverResponse>> SendPhotoAsync(string fileName) =>
        _service.UpdateCNHImageAsync(_driver.Id, new UpdateDriverCNHImageRequest
        {
            ImageStream = new MemoryStream([1, 2, 3]),
            FileName = fileName,
            ContentType = "image/png"
        });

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
}
