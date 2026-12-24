using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>What a client is answered when the system cannot do the work, and when it says no (#163).</summary>
[Collection(ApiCollection.Name)]
public class ErrorStatusTests(ApiFixture api) : IAsyncLifetime
{
    // A port where nothing listens. The names are ones that would be recognised if they reached an answer.
    private const string DatabaseThatDoesNotAnswer = "Host=127.0.0.1;Port=1;Database=hidden_database;Username=hidden_user;Timeout=2";

    private const string UnknownId = "11111111-1111-1111-1111-111111111111";

    private static readonly string[] InternalDetails = ["Exception", "Npgsql", "127.0.0.1", "hidden_", "connect", "   at ", ".cs"];

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData("Testing")]
    [InlineData("Production")]
    public async Task With_the_database_unreachable_a_list_and_a_read_by_id_answer_500_with_no_internal_detail(string environment)
    {
        await using var host = api.NewHost(b => b
            .UseEnvironment(environment)
            .UseSetting("ConnectionStrings:DefaultConnection", DatabaseThatDoesNotAnswer));
        using var client = host.CreateClient();

        await AssertAnswersTheGeneric500Async(await client.GetAsync("/api/admin/motorcycles", TestContext.Current.CancellationToken));
        await AssertAnswersTheGeneric500Async(await client.GetAsync($"/api/drivers/{UnknownId}", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task With_the_database_unreachable_a_sign_up_answers_500_with_no_internal_detail()
    {
        await using var host = api.NewHost(b => b.UseSetting("ConnectionStrings:DefaultConnection", DatabaseThatDoesNotAnswer));
        using var client = host.CreateClient();

        await AssertAnswersTheGeneric500Async(await client.PostAsJsonAsync("/api/drivers",
            new { identifier = "DRV-001", name = "Driver One", cnpj = "12345678000195", birthDate = "1990-05-15", cnhNumber = "12345678901", cnhType = "A" },
            TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("/api/admin/motorcycles/" + UnknownId, "Motorcycle not found")]
    [InlineData("/api/drivers/" + UnknownId, "Driver not found")]
    [InlineData("/api/drivers/by-identifier/nobody", "Driver not found")]
    [InlineData("/api/rentals/" + UnknownId, "Rental not found")]
    public async Task An_unknown_id_still_answers_404(string path, string message)
    {
        var answer = await api.Client.ReadAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, answer.Status);
        Assert.Equal([message], answer.Errors);
    }

    [Fact]
    public async Task A_second_driver_with_the_same_identifier_is_still_refused_with_400_and_the_same_message()
    {
        await api.Client.SignUpDriverAsync(identifier: "DRV-001", cnpj: "12345678000195", cnhNumber: "12345678901");

        var second = await api.Client.SignUpDriverAsync(identifier: "DRV-001", cnpj: "98765432000110", cnhNumber: "10987654321");

        Assert.Equal(HttpStatusCode.BadRequest, second.Status);
        Assert.Equal(["An error occurred while creating the driver"], second.Errors);
        Assert.Equal(1, await api.OnDatabaseAsync(db => db.Drivers.CountAsync()));
    }

    [Fact]
    public async Task Of_twelve_deletes_of_one_motorcycle_together_one_is_done_and_the_others_are_refusals()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();

        var answers = await Task.WhenAll(Enumerable.Range(0, 12).Select(async _ =>
            (await api.Client.DeleteAsync($"/api/admin/motorcycles/{motorcycle.Id}", TestContext.Current.CancellationToken)).StatusCode));

        Assert.Single(answers, HttpStatusCode.OK);
        Assert.All(answers, status => Assert.Contains(status, new[] { HttpStatusCode.OK, HttpStatusCode.BadRequest, HttpStatusCode.NotFound }));
    }

    private static async Task AssertAnswersTheGeneric500Async(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var body = JsonDocument.Parse(text).RootElement;
        Assert.Equal(["success", "data", "message", "errors"], body.EnumerateObject().Select(p => p.Name));
        Assert.False(body.GetProperty("success").GetBoolean());
        Assert.Equal("An error occurred while processing your request", Assert.Single(body.GetProperty("errors").EnumerateArray()).GetString());
        Assert.All(InternalDetails, detail => Assert.DoesNotContain(detail, text, StringComparison.OrdinalIgnoreCase));
    }
}
