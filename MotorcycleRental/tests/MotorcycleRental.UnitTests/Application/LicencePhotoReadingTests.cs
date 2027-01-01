using Microsoft.Extensions.Logging.Abstractions;
using MotorcycleRental.Application.Common;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Application.DTOs.Driver;
using MotorcycleRental.Application.Services;
using MotorcycleRental.Application.Validators;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>Who reads the photo of a licence, and what is told when it is not there (#24).</summary>
public class LicencePhotoReadingTests : IDisposable
{
    private const string NoPhoto = "No photo of this driver is stored";

    private static readonly FixedClock Today = FixedClock.On(2030, 6, 10);

    private readonly FakeUnitOfWork _unitOfWork = new();

    public void Dispose() => _unitOfWork.Dispose();
    private readonly RecordingStorage _storage = new();
    private readonly Driver _driver = Renting.Driver(withPhoto: false);

    public LicencePhotoReadingTests() => _unitOfWork.Drivers.Items.Add(_driver);

    /// <summary>A new photo of the driver takes the place of what is stored.</summary>
    private void Replace(string file, byte[] content)
    {
        _storage.Stored.Clear();
        var name = $"cnh/{_driver.Id}/{file}";
        _storage.Stored.Add((name, "not read", content));
        _driver.UpdateCNHImage(name);
    }

    private Task<ApiResponse<DriverCNHImage>> ReadAsync(Caller? caller = null, Guid? id = null) =>
        new DriverService(_unitOfWork, _storage, new CreateDriverRequestValidator(Today), NullLogger<DriverService>.Instance, Today)
            .GetCNHImageAsync(id ?? _driver.Id, caller ?? Renting.Person);

    private static void AssertNotFound(string sentence, ApiResponse<DriverCNHImage> response)
    {
        Assert.Equal(ErrorKind.NotFound, response.Kind);
        Assert.Equal([sentence], response.Errors);
    }

    [Theory]
    [InlineData("ana", false)]
    [InlineData("carla", true)]
    public async Task The_driver_and_an_administrator_read_the_photo_with_the_type_of_its_format(string who, bool isAdministrator)
    {
        Replace("photo.bmp", Photos.Bmp);

        var response = await ReadAsync(new Caller(who, isAdministrator));

        Assert.True(response.Success, string.Join("; ", response.Errors));
        Assert.Equal("image/bmp", response.Data!.ContentType);
        Assert.Equal(Photos.Bmp, response.Data.Content);
    }

    [Fact]
    public async Task Another_driver_is_told_the_same_as_of_an_id_nobody_has()
    {
        Replace("photo.png", Photos.Png);

        AssertNotFound("Driver not found", await ReadAsync(new Caller("bruno", IsAdministrator: false)));
        AssertNotFound("Driver not found", await ReadAsync(id: Guid.NewGuid()));
    }

    [Fact]
    public async Task A_driver_with_no_photo_is_told_so_and_the_storage_is_not_asked()
    {
        var reads = 0;
        _storage.BeforeARead = () => reads++;

        AssertNotFound(NoPhoto, await ReadAsync());
        Assert.Equal(0, reads);
    }

    [Fact]
    public async Task A_photo_that_is_not_in_the_storage_is_looked_for_twice_and_no_more()
    {
        Replace("photo.png", Photos.Png);
        var reads = 0;
        _storage.BeforeARead = () => { reads++; _storage.Stored.Clear(); };

        AssertNotFound(NoPhoto, await ReadAsync());
        Assert.Equal(2, reads);
    }

    [Fact]
    public async Task A_photo_replaced_between_the_two_readings_gives_the_new_one()
    {
        Replace("photo.png", Photos.Png);
        var replaced = false;
        _storage.BeforeARead = () =>
        {
            if (!replaced) Replace("new.jpg", Photos.Jpeg);
            replaced = true;
        };

        var response = await ReadAsync();

        Assert.Equal("image/jpeg", response.Data?.ContentType);
        Assert.Equal(Photos.Jpeg, response.Data!.Content);
    }
}
