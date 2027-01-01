using Microsoft.Extensions.Logging.Abstractions;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Application.DTOs.Driver;
using MotorcycleRental.Application.Services;
using MotorcycleRental.Application.Validators;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>What a photo does to the ones the driver had, and what is left when its save fails (#24).</summary>
public class LicencePhotoReplacementTests : IDisposable
{
    private static readonly FixedClock Today = FixedClock.On(2030, 6, 10);

    private readonly FakeUnitOfWork _unitOfWork = new();

    public void Dispose() => _unitOfWork.Dispose();
    private readonly RecordingStorage _storage = new();
    private readonly Driver _driver = Renting.Driver();
    private readonly string _previous;
    private readonly string _leftover;
    private readonly string _ofAnother = $"cnh/{Guid.NewGuid()}/other.png";

    public LicencePhotoReplacementTests()
    {
        (_previous, _leftover) = ($"cnh/{_driver.Id}/previous.png", $"cnh/{_driver.Id}/leftover.bmp");
        _unitOfWork.Drivers.Items.Add(_driver);
        foreach (var name in new[] { _previous, _leftover, _ofAnother }) Store(name);
        _driver.UpdateCNHImage(_previous);
    }

    private void Store(string name) => _storage.Stored.Add((name, "image/png", Photos.Png));

    private Task<ApiResponse<DriverResponse>> SendAsync(byte[]? content = null) =>
        new DriverService(_unitOfWork, _storage, new CreateDriverRequestValidator(Today), NullLogger<DriverService>.Instance, Today)
            .UpdateCNHImageAsync(_driver.Id, new UpdateDriverCNHImageRequest { ImageStream = new MemoryStream(content ?? Photos.Png), FileName = "cnh.png" }, Renting.Person);

    [Fact]
    public async Task Everything_the_driver_had_is_removed_after_the_save_and_never_before()
    {
        List<string> atTheSave = [];
        _unitOfWork.BeforeTheCommit = () => atTheSave = [.. _storage.Uploaded];

        var response = await SendAsync();

        Assert.True(response.Success, string.Join("; ", response.Errors));
        Assert.Equal([_previous, _leftover, _ofAnother, _driver.CNHImageUrl!], atTheSave);
        Assert.Equal([_ofAnother, _driver.CNHImageUrl!], _storage.Uploaded);
        Assert.NotEqual(_previous, _driver.CNHImageUrl);
    }

    [Fact]
    public async Task A_photo_that_another_request_uploaded_meanwhile_is_not_removed()
    {
        var meanwhile = $"cnh/{_driver.Id}/meanwhile.png";
        _unitOfWork.BeforeTheCommit = () => Store(meanwhile);

        Assert.True((await SendAsync()).Success);

        Assert.Contains(meanwhile, _storage.Uploaded);
    }

    public static readonly TheoryData<Exception> Refusals =
        [new ConcurrencyConflictException("changed"), new BusinessRuleException("TEST", "refused")];

    [Theory]
    [MemberData(nameof(Refusals), DisableDiscoveryEnumeration = true)]
    public async Task A_photo_whose_save_is_refused_removes_itself_and_nothing_else(Exception refusal)
    {
        _unitOfWork.NextCommitFailsWith = refusal;

        var response = await SendAsync();

        Assert.Equal(ErrorKind.Refusal, response.Kind);
        Assert.Equal([_previous, _leftover, _ofAnother], _storage.Uploaded);
    }

    /// <summary>The database may have saved before its answer was lost, and then the new photo is the one of the driver.</summary>
    [Fact]
    public async Task A_save_that_fails_with_no_refusal_removes_nothing()
    {
        _unitOfWork.NextCommitFailsWith = new TimeoutException("No answer in time");

        await Assert.ThrowsAsync<TimeoutException>(() => SendAsync());

        Assert.Equal(4, _storage.Stored.Count);
    }

    [Fact]
    public async Task A_photo_that_is_not_accepted_touches_nothing()
    {
        var response = await SendAsync(Photos.Jpeg);

        Assert.Equal(ErrorKind.Validation, response.Kind);
        Assert.Equal([_previous, _leftover, _ofAnother], _storage.Uploaded);
        Assert.Equal(_previous, _driver.CNHImageUrl);
    }
}
