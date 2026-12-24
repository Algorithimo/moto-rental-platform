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
        await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken));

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

    public static Task<Answer> SignUpDriverAsync(this HttpClient client, string cnhType = "A", string identifier = "DRV-001",
        string cnpj = "12345678000195", string cnhNumber = "12345678901") =>
        client.PostAsync("/api/drivers", new { identifier, name = "Driver One", cnpj, birthDate = "1990-05-15", cnhNumber, cnhType });

    public static Task<Answer> RentAsync(this HttpClient client, Guid driverId, Guid motorcycleId, string plan = "Days7") =>
        client.PostAsync("/api/rentals", new { driverId, motorcycleId, plan });
}
