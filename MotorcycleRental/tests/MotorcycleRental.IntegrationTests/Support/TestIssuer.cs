using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>
/// An identity provider in memory: the calls the API makes to its provider end here. Its key is made at each run, so
/// none is versioned.
/// </summary>
public sealed class TestIssuer : HttpMessageHandler
{
    public const string Issuer = "https://issuer.test/realms/suite";
    public const string Audience = "moto-rental-api";

    /// <summary>The person of a token, when the test names none: person number 1.</summary>
    public const string Subject = "1f0a7c52-0000-4000-8000-000000000001";

    /// <summary>What the provider calls person number <paramref name="number"/>.</summary>
    public static string Person(int number) => $"1f0a7c52-0000-4000-8000-{number:D12}";

    private RsaSecurityKey _key = NewKey();

    /// <summary>The addresses the API asked for, in order.</summary>
    public ConcurrentQueue<string> Calls { get; } = [];

    /// <summary>The calls that have no answer yet.</summary>
    public int Running => _running;

    private int _running;

    /// <summary>What happens before a call is answered: a failure or a wait that the test wants, by the address asked for.</summary>
    public Func<string, CancellationToken, Task> Before { get; set; } = Works;

    public static Task Works(string address, CancellationToken cancellationToken) => Task.CompletedTask;

    public static Task IsDown(string address, CancellationToken cancellationToken) => throw new HttpRequestException("the provider is down, on purpose");

    /// <summary>Accepts the call and never answers.</summary>
    public static Task IsSilent(string address, CancellationToken cancellationToken) => Task.Delay(Timeout.Infinite, cancellationToken);

    /// <summary>From now on the provider signs with a new key and publishes only that one.</summary>
    public void ChangeKey() => _key = NewKey();

    /// <summary>A key nobody publishes, for a token this provider did not sign.</summary>
    public static RsaSecurityKey NewKey() => new(RSA.Create(2048)) { KeyId = Guid.NewGuid().ToString("N") };

    /// <summary>A token as the local provider writes it, with what a test wants different.</summary>
    public string Token(string[]? roles, Action<SecurityTokenDescriptor>? change = null, string subject = Subject)
    {
        var now = DateTime.UtcNow;
        var token = new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            IssuedAt = now,
            NotBefore = null,
            Expires = now.AddHours(1),
            Claims = new Dictionary<string, object> { ["sub"] = subject },
            SigningCredentials = new SigningCredentials(_key, SecurityAlgorithms.RsaSha256)
        };
        if (roles is not null) token.Claims["roles"] = roles;
        change?.Invoke(token);
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(token);
    }

    /// <summary>Makes the API of a host ask this provider.</summary>
    public void Serve(IWebHostBuilder builder)
    {
        builder.UseSetting("Authentication:Issuer", Issuer);
        builder.ConfigureTestServices(services => services.Configure<JwtBearerOptions>(
            JwtBearerDefaults.AuthenticationScheme, options => options.BackchannelHttpHandler = this));
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Calls.Enqueue(request.RequestUri!.AbsolutePath);
        Interlocked.Increment(ref _running);
        try
        {
            await Before(request.RequestUri.AbsolutePath, cancellationToken);
        }
        finally
        {
            Interlocked.Decrement(ref _running);
        }

        var parameters = _key.Rsa.ExportParameters(includePrivateParameters: false);
        object? answer = request.RequestUri.AbsolutePath switch
        {
            "/realms/suite/.well-known/openid-configuration" => new { issuer = Issuer, jwks_uri = $"{Issuer}/keys" },
            "/realms/suite/keys" => new
            {
                keys = new[]
                {
                    new
                    {
                        kty = "RSA", use = "sig", alg = "RS256", kid = _key.KeyId,
                        n = Base64UrlEncoder.Encode(parameters.Modulus), e = Base64UrlEncoder.Encode(parameters.Exponent)
                    }
                }
            },
            _ => null
        };
        return answer is null
            ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : new HttpResponseMessage { Content = new StringContent(JsonSerializer.Serialize(answer)) };
    }
}
