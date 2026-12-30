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
}
