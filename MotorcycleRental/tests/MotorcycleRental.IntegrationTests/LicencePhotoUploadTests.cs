using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// The licence photo sent through the API, with the storage of the host: a folder <c>temp-storage</c> under the
/// folder the tests run from (#158).
/// </summary>
[Collection(ApiCollection.Name)]
public class LicencePhotoUploadTests(ApiFixture api) : IAsyncLifetime
{
    private static readonly string StorageFolder = Path.Combine(Directory.GetCurrentDirectory(), "temp-storage");

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static async Task<Answer> UploadPhotoAsync(HttpClient client, Guid driverId, string fileName)
    {
        using var file = new ByteArrayContent([0x89, 0x50, 0x4E, 0x47]);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        using var form = new MultipartFormDataContent();
        form.Add(file, "file", fileName);

        var response = await client.PostAsync($"/api/drivers/{driverId}/cnh-image", form, TestContext.Current.CancellationToken);
        return new Answer(response.StatusCode, await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_photo_named_with_parent_folders_is_stored_inside_the_folder_of_its_driver()
    {
        var driverId = (await api.Client.SignUpDriverAsync()).Id;
        var folderOfTheDriver = Path.Combine(StorageFolder, "cnh", driverId.ToString());
        var sentName = $"../../../../escaped-{Guid.NewGuid():N}.png";
        var whereTheSentNameLeads = Path.GetFullPath(Path.Combine(folderOfTheDriver, sentName));

        try
        {
            var answer = await UploadPhotoAsync(api.Client, driverId, sentName);

            Assert.Equal(HttpStatusCode.OK, answer.Status);
            var url = answer.Data.GetProperty("cnhImageUrl").GetString()!;
            Assert.Matches($"^/temp-storage/cnh/{driverId}/[0-9a-f]{{32}}\\.png$", url);

            var stored = await api.OnDatabaseAsync(db => db.Drivers.AsNoTracking().SingleAsync());
            Assert.Equal(url, stored.CNHImageUrl);

            Assert.True(File.Exists(Path.Combine(folderOfTheDriver, Path.GetFileName(url))), "the photo is in the folder of its driver");
            Assert.False(File.Exists(whereTheSentNameLeads), $"a file was written at {whereTheSentNameLeads}");
        }
        finally
        {
            if (File.Exists(whereTheSentNameLeads)) File.Delete(whereTheSentNameLeads);
            if (Directory.Exists(folderOfTheDriver)) Directory.Delete(folderOfTheDriver, recursive: true);
        }
    }
}
