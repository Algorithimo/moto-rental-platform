using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>What the API answered: the status, the type of the body and the body. A refusal is read through <see cref="Refusals"/>.</summary>
public sealed record Answer(HttpStatusCode Status, string? MediaType, string? Location, JsonElement Body)
{
    public static async Task<Answer> FromAsync(HttpResponseMessage response) => new(
        response.StatusCode,
        response.Content.Headers.ContentType?.MediaType,
        response.Headers.Location?.OriginalString,
        // a photo has no JSON to read, and its body stays undefined
        response.Content.Headers.ContentType?.MediaType is { } type && type.EndsWith("json", StringComparison.Ordinal)
            ? await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)
            : default);

    public override string ToString() => $"{(int)Status} {MediaType} {Body}";

    public JsonElement Data => Body.GetProperty("data");

    public Guid Id => Data.GetProperty("id").GetGuid();

    public decimal Amount(string name) => Data.GetProperty(name).GetDecimal();

    public DateTime Day(string name) => Data.GetProperty(name).GetDateTime();
}

/// <summary>The requests of the happy path, as a client would send them.</summary>
public static class Api
{
    public static async Task<Answer> PostAsync(this HttpClient client, string path, object body)
    {
        var response = await client.PostAsJsonAsync(path, body, TestContext.Current.CancellationToken);
        return await Answer.FromAsync(response);
    }

    public static async Task<Answer> ReadAsync(this HttpClient client, string path)
    {
        var response = await client.GetAsync(path, TestContext.Current.CancellationToken);
        return await Answer.FromAsync(response);
    }

    public static Task<Answer> RegisterMotorcycleAsync(this HttpClient client, string plate = "ABC1D23", string identifier = "MOTO-001", int year = 2030) =>
        client.PostAsync("/api/admin/motorcycles", new { identifier, year, model = "Model A", plate });

    public static Task<Answer> SignUpDriverAsync(this HttpClient client, string cnhType = "A",
        string cnpj = "12345678000195", string cnhNumber = "12345678901") =>
        client.PostAsync("/api/drivers", new { name = "Driver One", cnpj, birthDate = "1990-05-15", cnhNumber, cnhType });

    /// <summary>A driver who may rent: signs up and sends the photo of the licence. Answers the sign-up.</summary>
    public static async Task<Answer> SignUpWithPhotoAsync(this HttpClient client, string cnhType = "A",
        string cnpj = "12345678000195", string cnhNumber = "12345678901")
    {
        var driver = await client.SignUpDriverAsync(cnhType, cnpj, cnhNumber);
        await client.SendPhotoAsync(driver.Id);
        return driver;
    }

    /// <summary>Sends a licence photo that is accepted.</summary>
    public static async Task SendPhotoAsync(this HttpClient client, Guid driver)
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent(Photos.Png), "file", "cnh.png" } };
        using var sent = await client.PostAsync($"/api/drivers/{driver}/cnh-image", form, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, sent.StatusCode);
    }

    /// <summary>The rental that the list of the driver has, when it has one and no other.</summary>
    public static async Task<JsonElement> OnlyRentalOfAsync(this HttpClient client, Guid driver) =>
        Assert.Single((await client.ReadAsync($"/api/rentals/driver/{driver}")).Data.GetProperty("items").EnumerateArray());

    public static Task<Answer> RentAsync(this HttpClient client, Guid motorcycleId, string plan = "Days7") =>
        client.PostAsync("/api/rentals", new { motorcycleId, plan });
}
