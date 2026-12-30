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

    private RsaSecurityKey _key = NewKey();

    /// <summary>The addresses the API asked for, in order.</summary>
    public ConcurrentQueue<string> Calls { get; } = [];

    /// <summary>A key nobody publishes, for a token this provider did not sign.</summary>
    public static RsaSecurityKey NewKey() => new(RSA.Create(2048)) { KeyId = Guid.NewGuid().ToString("N") };

    /// <summary>A token as the local provider writes it, with what a test wants different.</summary>
    public string Token(string[]? roles, Action<SecurityTokenDescriptor>? change = null)
    {
        var now = DateTime.UtcNow;
        var token = new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            IssuedAt = now,
            NotBefore = null,
            Expires = now.AddHours(1),
            Claims = new Dictionary<string, object> { ["sub"] = "1f0a7c52-0000-4000-8000-000000000028" },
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

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Calls.Enqueue(request.RequestUri!.AbsolutePath);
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
        return Task.FromResult(answer is null
            ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : new HttpResponseMessage { Content = new StringContent(JsonSerializer.Serialize(answer)) });
    }
}
