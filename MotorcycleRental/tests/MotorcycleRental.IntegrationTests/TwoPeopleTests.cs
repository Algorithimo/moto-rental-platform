using System.Net;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>The path of the product walked by two people, each with one role (#28).</summary>
[Collection(ApiCollection.Name)]
public class TwoPeopleTests(ApiFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task From_the_sign_up_to_the_return()
    {
        using var administrator = api.NewClient().SignIn(api.Issuer.Token(["admin"]));
        using var person = api.NewClient().SignIn(api.Issuer.Token(["driver"]));

        var motorcycle = await administrator.RegisterMotorcycleAsync();
        motorcycle.AssertCreated();
        var driver = await person.SignUpDriverAsync();
        driver.AssertCreated();

        var folder = Path.Combine(Directory.GetCurrentDirectory(), "temp-storage", "cnh", driver.Id.ToString());
        try
        {
            using var photo = new MultipartFormDataContent { { new ByteArrayContent([1, 2, 3]), "file", "licence.png" } };
            using var sent = await person.PostAsync($"/api/drivers/{driver.Id}/cnh-image", photo, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, sent.StatusCode);
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }

        var available = await person.ReadAsync("/api/motorcycles/available");
        Assert.Equal(motorcycle.Id, Assert.Single(available.Data.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());

        var rental = await person.RentAsync(driver.Id, motorcycle.Id);
        rental.AssertCreated();
        var simulated = await person.PostAsync($"/api/rentals/{rental.Id}/simulate-return", new { returnDate = "2030-06-18" });
        var returned = await person.PostAsync($"/api/rentals/{rental.Id}/return", new { returnDate = "2030-06-18" });

        Assert.Equal((HttpStatusCode.OK, 210m), (simulated.Status, simulated.Amount("finalAmount")));
        Assert.Equal((HttpStatusCode.OK, 210m, "Completed"), (returned.Status, returned.Amount("finalAmount"), returned.Data.GetProperty("status").GetString()));
    }

    /// <summary>The refusal stays for who signed in (PA-97); with no token nothing tells whether the number exists.</summary>
    [Fact]
    public async Task Only_who_signed_in_learns_that_a_company_number_exists()
    {
        using var person = api.NewClient().SignIn(api.Issuer.Token(["driver"]));
        (await person.SignUpDriverAsync()).AssertCreated();

        using var another = api.NewClient().SignIn(api.Issuer.Token(["driver"], subject: TestIssuer.Person(2)));
        (await another.SignUpDriverAsync(identifier: "DRV-002", cnhNumber: "10987654321")).AssertRefused("CNPJ already exists");

        person.SignIn(null);
        var known = await person.SignUpDriverAsync(identifier: "DRV-002", cnhNumber: "10987654321");
        var unknown = await person.SignUpDriverAsync(identifier: "DRV-002", cnpj: "22345678000195", cnhNumber: "10987654321");
        Assert.Equal((HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized), (known.Status, unknown.Status));
        Assert.Equal(known.Body.GetProperty("detail").GetString(), unknown.Body.GetProperty("detail").GetString());
    }
}
