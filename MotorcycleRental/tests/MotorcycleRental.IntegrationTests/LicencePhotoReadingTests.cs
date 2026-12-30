using System.Net;
using Azure.Storage.Blobs;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>The licence photo read back through the API (#24).</summary>
[Collection(ApiCollection.Name)]
public sealed class LicencePhotoReadingTests(ApiFixture api) : IAsyncLifetime
{
    private const string NoPhoto = "No photo of this driver is stored";
    private const string Failed = "An error occurred while processing your request";

    private readonly StorageDoor _door = new();
    private readonly HttpClient _driver = api.DriverNumber(1);

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _driver.Dispose();
        _door.Dispose();
        return ValueTask.CompletedTask;
    }

    private WebApplicationFactory<Program> Host() => api.NewHost(b => b.ConfigureTestServices(services =>
    {
        services.RemoveAll<BlobClientOptions>();
        services.AddSingleton(_door.Options(TimeSpan.FromSeconds(0.5)));
    }));

    private static string PhotoOf(Guid driver) => $"/api/drivers/{driver}/cnh-image";

    private async Task SendAsync(Guid driver, byte[] content, string name)
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent(content), "file", name } };
        using var response = await _driver.PostAsync(PhotoOf(driver), form, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private async Task<Guid> DriverWithAsync(byte[]? photo = null, string name = "cnh.png")
    {
        var driver = (await _driver.SignUpDriverAsync()).Id;
        if (photo is not null) await SendAsync(driver, photo, name);
        return driver;
    }

    private static async Task AssertPhotoAsync(HttpClient client, string address, byte[] content, string mediaType)
    {
        using var response = await client.GetAsync(address, TestContext.Current.CancellationToken);
        Assert.Equal((HttpStatusCode.OK, mediaType), (response.StatusCode, response.Content.Headers.ContentType?.MediaType));
        // the bytes are of who sent them: a browser is told not to take them for a page
        Assert.Equal(["nosniff"], response.Headers.GetValues("X-Content-Type-Options"));
        Assert.Equal(content, await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("cnh.png", "image/png")]
    [InlineData("cnh.BMP", "image/bmp")]
    [InlineData("cnh.jpg", "image/jpeg")]
    [InlineData("cnh.jpeg", "image/jpeg")]
    public async Task The_driver_and_the_administrator_read_the_bytes_that_were_sent_at_the_address_of_the_answer(string name, string mediaType)
    {
        var content = mediaType switch { "image/png" => Photos.Png, "image/bmp" => Photos.Bmp, _ => Photos.Jpeg };
        await DriverWithAsync(content, name);
        using var administrator = api.Person(3, roles: "admin");
        var address = (await _driver.ReadAsync("/api/drivers/me")).Data.GetProperty("cnhImageUrl").GetString()!;

        await AssertPhotoAsync(_driver, address, content, mediaType);
        await AssertPhotoAsync(administrator, address, content, mediaType);
    }

    [Fact]
    public async Task Who_may_not_read_the_photo_is_not_told_whether_there_is_one()
    {
        var driver = await DriverWithAsync(Photos.Png);
        using var nobody = api.NewClient().SignIn(null);
        using var noRole = api.NewClient().SignIn(api.Issuer.Token(roles: null));
        using var another = api.DriverNumber(2);

        Assert.Equal(HttpStatusCode.Unauthorized, (await nobody.ReadAsync(PhotoOf(driver))).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await noRole.ReadAsync(PhotoOf(driver))).Status);
        (await another.ReadAsync(PhotoOf(driver))).AssertNotFound("Driver not found");
        (await another.ReadAsync(PhotoOf(Guid.NewGuid()))).AssertNotFound("Driver not found");
    }

    [Fact]
    public async Task A_driver_with_no_photo_or_whose_photo_is_not_in_the_container_is_told_so()
    {
        var driver = await DriverWithAsync();
        (await _driver.ReadAsync(PhotoOf(driver))).AssertNotFound(NoPhoto);

        await SendAsync(driver, Photos.Png, "cnh.png");
        var name = Assert.Single(await api.PhotosOfAsync(driver));
        await api.Photos.DeleteBlobAsync(name, cancellationToken: TestContext.Current.CancellationToken);

        (await _driver.ReadAsync(PhotoOf(driver))).AssertNotFound(NoPhoto);
        Assert.Equal(name, await api.OnDatabaseAsync(db => db.Drivers.Select(d => d.CNHImageUrl).SingleAsync()));
    }

    /// <summary>The first reading of the driver is still tracked by the object mapper: the second one has to ask the database.</summary>
    [Fact]
    public async Task A_photo_replaced_after_the_driver_was_read_is_answered_with_the_new_one()
    {
        var driver = await DriverWithAsync(Photos.Png);
        await using var host = Host();
        using var client = api.Person(1, host, "driver");
        var replaced = false;
        _door.Before = async call =>
        {
            if (call != StorageCall.Read || replaced) return;
            replaced = true;
            await SendAsync(driver, Photos.Bmp, "cnh.bmp");
        };

        await AssertPhotoAsync(client, PhotoOf(driver), Photos.Bmp, "image/bmp");

        Assert.True(replaced, "The photo was not replaced meanwhile");
    }

    [Theory]
    [InlineData(StorageFailure.Refused)]
    [InlineData(StorageFailure.Silent)]
    [InlineData(StorageFailure.StopsHalfWay)]
    public async Task With_the_storage_out_the_answer_is_500_and_the_photo_is_read_when_it_comes_back(StorageFailure failure)
    {
        var driver = await DriverWithAsync(Photos.Png);
        await using var host = Host();
        using var client = api.Person(1, host, "driver");
        _door.Fail(StorageCall.Read, failure);

        (await client.ReadAsync(PhotoOf(driver))).AssertProblem(HttpStatusCode.InternalServerError, Failed);

        _door.Open();
        await AssertPhotoAsync(client, PhotoOf(driver), Photos.Png, "image/png");
    }
}
