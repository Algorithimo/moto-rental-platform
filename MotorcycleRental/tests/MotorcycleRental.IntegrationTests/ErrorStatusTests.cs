using System.Net;
using System.Net.Http.Json;
using System.Text;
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
    [InlineData("GET", "/api/admin/motorcycles/" + UnknownId, null, "Motorcycle not found")]
    [InlineData("PUT", "/api/admin/motorcycles/" + UnknownId + "/plate", """{"plate":"XYZ9876"}""", "Motorcycle not found")]
    [InlineData("DELETE", "/api/admin/motorcycles/" + UnknownId, null, "Motorcycle not found")]
    [InlineData("GET", "/api/drivers/" + UnknownId, null, "Driver not found")]
    [InlineData("GET", "/api/drivers/by-identifier/nobody", null, "Driver not found")]
    [InlineData("GET", "/api/rentals/" + UnknownId, null, "Rental not found")]
    [InlineData("POST", "/api/rentals/" + UnknownId + "/simulate-return", """{"returnDate":"2030-06-20"}""", "Rental not found")]
    [InlineData("POST", "/api/rentals/" + UnknownId + "/return", """{"returnDate":"2030-06-20"}""", "Rental not found")]
    public async Task An_unknown_id_still_answers_404(string method, string path, string? body, string message)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (body is not null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");

        (await Answer.FromAsync(await api.Client.SendAsync(request, TestContext.Current.CancellationToken))).AssertNotFound(message);
    }

    [Fact]
    public async Task A_photo_of_an_unknown_driver_still_answers_404()
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent([1, 2, 3]), "file", "cnh.png" } };

        (await Answer.FromAsync(await api.Client.PostAsync($"/api/drivers/{UnknownId}/cnh-image", form, TestContext.Current.CancellationToken)))
            .AssertNotFound("Driver not found");
    }

    [Fact]
    public async Task A_rental_for_an_unknown_driver_or_of_an_unknown_motorcycle_still_answers_404()
    {
        var driver = await api.Client.SignUpDriverAsync();
        var motorcycle = await api.Client.RegisterMotorcycleAsync();

        var noDriver = await api.Client.RentAsync(Guid.Parse(UnknownId), motorcycle.Id);
        var noMotorcycle = await api.Client.RentAsync(driver.Id, Guid.Parse(UnknownId));

        noDriver.AssertNotFound("Driver not found");
        noMotorcycle.AssertNotFound("Motorcycle not found");
    }

    [Fact]
    public async Task A_second_driver_with_the_same_identifier_is_told_that_the_identifier_already_exists()
    {
        await api.Client.SignUpDriverAsync(identifier: "DRV-001", cnpj: "12345678000195", cnhNumber: "12345678901");

        var second = await api.Client.SignUpDriverAsync(identifier: "DRV-001", cnpj: "98765432000110", cnhNumber: "10987654321");

        second.AssertRefused("Identifier already exists");
        Assert.Equal(1, await api.OnDatabaseAsync(db => db.Drivers.CountAsync()));
    }

    [Fact]
    public async Task Of_twelve_deletes_of_one_motorcycle_together_one_is_done_and_the_others_are_refusals()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();

        var answers = await Together.RunAsync(Enumerable.Range(0, 12).Select(_ => (Func<Task<Answer>>)(async () => await Answer.FromAsync(
            await api.Client.DeleteAsync($"/api/admin/motorcycles/{motorcycle.Id}", TestContext.Current.CancellationToken)))));

        Assert.Single(answers, a => a.Status == HttpStatusCode.OK);
        // A loser either met the winner when saving, or came late and found nothing
        Assert.All(answers.Where(a => a.Status != HttpStatusCode.OK), a =>
        {
            if (a.Status == HttpStatusCode.NotFound) a.AssertNotFound("Motorcycle not found");
            else a.AssertRefused("The motorcycle was changed or deleted by another request. Read it again and repeat the operation");
        });
    }

    private static async Task AssertAnswersTheGeneric500Async(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        (await Answer.FromAsync(response)).AssertProblem(HttpStatusCode.InternalServerError, "An error occurred while processing your request");
        Assert.All(InternalDetails, detail => Assert.DoesNotContain(detail, text, StringComparison.OrdinalIgnoreCase));
    }
}
