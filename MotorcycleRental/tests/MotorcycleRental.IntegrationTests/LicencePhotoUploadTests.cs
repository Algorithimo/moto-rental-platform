using System.Net;
using System.Net.Http.Headers;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// The licence photo sent through the API, with the emulator of the storage (#24).
/// </summary>
[Collection(ApiCollection.Name)]
public class LicencePhotoUploadTests(ApiFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static async Task<Answer> UploadPhotoAsync(HttpClient client, Guid driverId, string fileName)
    {
        using var file = new ByteArrayContent(Photos.Png);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        using var form = new MultipartFormDataContent();
        form.Add(file, "file", fileName);

        var response = await client.PostAsync($"/api/drivers/{driverId}/cnh-image", form, TestContext.Current.CancellationToken);
        return await Answer.FromAsync(response);
    }

    [Fact]
    public async Task A_photo_named_with_parent_folders_is_stored_inside_the_folder_of_its_driver()
    {
        var driverId = (await api.Client.SignUpDriverAsync()).Id;

        var answer = await UploadPhotoAsync(api.Client, driverId, "../../../../escaped.png");

        Assert.Equal(HttpStatusCode.OK, answer.Status);
        var name = answer.Data.GetProperty("cnhImageUrl").GetString()!;
        Assert.Matches($"^cnh/{driverId}/[0-9a-f]{{32}}\\.png$", name);
        Assert.Equal(name, (await api.OnDatabaseAsync(db => db.Drivers.AsNoTracking().SingleAsync())).CNHImageUrl);
        Assert.Equal([name], await api.PhotosOfAsync(driverId));
    }
}
