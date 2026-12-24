using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// The shape of the refusals over every endpoint of the API (#132, ADR 0007). The endpoints are asked of the host, not
/// listed here: a new one is covered the day it is added. Each is called with what it cannot accept.
/// </summary>
[Collection(ApiCollection.Name)]
public partial class EveryEndpointTests(ApiFixture api) : IAsyncLifetime
{
    private const string UnknownId = "11111111-1111-1111-1111-111111111111";

    /// <summary>What must never reach a client: names of the code, stack traces, positions in the body.</summary>
    [GeneratedRegex(@"MotorcycleRental\.|System\.|Microsoft\.|Npgsql|Exception|Json|\$\.|Line ?Number|BytePosition|\.cs\b|   at |[A-Za-z]+Request\b|The request field", RegexOptions.IgnoreCase)]
    private static partial Regex Internal();

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private sealed record Endpoint(string Method, RoutePattern Route, IReadOnlyList<ParameterDescriptor> Parameters)
    {
        public Type? Body => Parameters.FirstOrDefault(p => p.BindingInfo?.BindingSource == BindingSource.Body)?.ParameterType;

        public bool TakesAFile => Parameters.Any(p => p.BindingInfo?.BindingSource == BindingSource.FormFile);

        public IEnumerable<ParameterDescriptor> Query => Parameters.Where(p => p.BindingInfo?.BindingSource == BindingSource.Query);

        /// <summary>The names of the fields of the body, as the request spells them.</summary>
        public string[] Fields => [.. Body!.GetProperties().Select(p => JsonNamingPolicy.CamelCase.ConvertName(p.Name))];

        /// <summary>The address with every parameter of the route replaced by the value.</summary>
        public string Path(string value) =>
            "/" + Regex.Replace(Route.RawText!.TrimStart('/'), @"\{[^}]+\}", value);

        public override string ToString() => $"{Method} {Route.RawText}";
    }

    /// <summary>
    /// Every endpoint of the host but the two probes of the platform (/health), which answer a word to a machine and
    /// refuse nothing.
    /// </summary>
    private List<Endpoint> Endpoints()
    {
        var endpoints = api.OnHost(services => services.GetRequiredService<EndpointDataSource>().Endpoints)
            .OfType<RouteEndpoint>()
            .Where(e => !e.RoutePattern.RawText!.TrimStart('/').StartsWith("health", StringComparison.Ordinal))
            .SelectMany(e => (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"]).Select(method =>
                new Endpoint(method, e.RoutePattern, [.. e.Metadata.GetMetadata<ActionDescriptor>()?.Parameters ?? []])))
            .ToList();

        Assert.Contains(endpoints, e => e.ToString() == "POST api/drivers");
        return endpoints;
    }

    /// <summary>Sends the request and proves that, if it was refused, the refusal has the shape and tells nothing internal.</summary>
    private static async Task<Answer> ProbeAsync(HttpClient client, string method, string path, HttpContent? content = null)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path) { Content = content };
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var sent = $"{method} {path} {(content is null ? "" : await content.ReadAsStringAsync(TestContext.Current.CancellationToken))}";

        Assert.False(Internal().IsMatch(text), $"{sent} -> {(int)response.StatusCode} {text}");
        Assert.True(response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType == "application/problem+json",
            $"{sent} -> {(int)response.StatusCode} {response.Content.Headers.ContentType} {text}");

        var answer = await Answer.FromAsync(response);
        if (!response.IsSuccessStatusCode) answer.AssertShape(response.StatusCode);
        return answer;
    }

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    [Fact]
    public async Task A_method_that_no_endpoint_accepts_is_answered_405_in_the_shape()
    {
        foreach (var endpoint in Endpoints())
        {
            (await ProbeAsync(api.Client, "PATCH", endpoint.Path(UnknownId))).AssertShape(HttpStatusCode.MethodNotAllowed);
        }
    }

    [Fact]
    public async Task An_address_that_does_not_exist_is_answered_404_in_the_shape()
    {
        (await ProbeAsync(api.Client, "GET", "/")).AssertShape(HttpStatusCode.NotFound);
        (await ProbeAsync(api.Client, "POST", "/api/nothing-here", Json("{}"))).AssertShape(HttpStatusCode.NotFound);
    }
}
