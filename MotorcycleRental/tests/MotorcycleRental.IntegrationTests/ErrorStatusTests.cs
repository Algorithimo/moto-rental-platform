using System.Net;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>What a client is answered when the system cannot do the work, and when it says no (#163).</summary>
[Collection(ApiCollection.Name)]
public class ErrorStatusTests(ApiFixture api) : IAsyncLifetime
{
    private const string UnknownId = "11111111-1111-1111-1111-111111111111";

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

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
}
