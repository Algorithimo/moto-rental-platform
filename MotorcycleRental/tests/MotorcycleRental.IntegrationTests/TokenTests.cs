using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>Which token the API believes, asked on the registration of a motorcycle (#28).</summary>
[Collection(ApiCollection.Name)]
public class TokenTests(ApiFixture api) : IAsyncLifetime
{
    private readonly HttpClient _client = api.NewClient();

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task A_good_token_is_accepted()
    {
        var answer = await _client.SignIn(api.Issuer.Token(["admin"])).RegisterMotorcycleAsync();

        answer.AssertCreated();
    }

    [Fact]
    public async Task With_no_token_the_answer_is_401() => await AssertRefusedAsync(token: null, HttpStatusCode.Unauthorized, SignInFirst);

    [Fact]
    public async Task With_another_role_the_answer_is_403() =>
        await AssertRefusedAsync(api.Issuer.Token(["driver"]), HttpStatusCode.Forbidden, "Your account is not allowed to do this. Use an account with the right role.");

    private const string SignInFirst = "Sign in to do this. If you had signed in, sign in again: your session may have ended.";

    /// <summary>The refusal says what to do, neither it nor its headers say what was wrong with the token, and nothing is stored.</summary>
    private async Task AssertRefusedAsync(string? token, HttpStatusCode status, string sentence)
    {
        using var response = await _client.SignIn(token).PostAsJsonAsync("/api/admin/motorcycles",
            new { identifier = "MOTO-001", year = 2024, model = "Model A", plate = "ABC1D23" }, TestContext.Current.CancellationToken);

        (await Answer.FromAsync(response)).AssertProblem(status, sentence);
        if (status == HttpStatusCode.Unauthorized) Assert.Equal("Bearer", Assert.Single(response.Headers.WwwAuthenticate).ToString());
        Assert.Equal((0, 0), await api.OnDatabaseAsync(async db => (await db.Motorcycles.CountAsync(), await db.OutboxMessages.CountAsync())));
    }
}
