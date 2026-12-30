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
    [GeneratedRegex(@"MotorcycleRental\.|System\.|Microsoft\.|Npgsql|Exception|JSON value|\$\.|LineNumber|BytePosition|\.cs\b|   at |[A-Za-z]+Request\b|The request field")]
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
    /// Every endpoint of the host but the health addresses (/health), which answer a machine and take nothing that could
    /// be wrong; the health checks accept any method. The one refusal of two of them, the 429 of the limit, is proven by
    /// <see cref="RequestLimitTests"/>.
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
            (await ProbeAsync(api.Client, "PATCH", endpoint.Path(UnknownId)))
                .AssertProblem(HttpStatusCode.MethodNotAllowed, "This address does not accept this method");
        }
    }

    [Fact]
    public async Task An_address_that_does_not_exist_is_answered_404_in_the_shape()
    {
        (await ProbeAsync(api.Client, "GET", "/")).AssertShape(HttpStatusCode.NotFound);
        (await ProbeAsync(api.Client, "POST", "/api/nothing-here", Json("{}"))).AssertShape(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task An_address_in_a_wrong_format_is_answered_400_and_never_500()
    {
        foreach (var endpoint in Endpoints())
        {
            // text in the place of an id. A NUL character in the path never gets here: the web server refuses it
            foreach (var parameter in endpoint.Parameters.Where(p => endpoint.Route.GetParameter(p.Name) is not null && p.ParameterType != typeof(string)))
            {
                HttpContent? content = endpoint.Body is not null ? Json("{}")
                    : endpoint.TakesAFile ? new MultipartFormDataContent { { new StringContent("x"), "other" } }
                    : null;
                var answer = await ProbeAsync(api.Client, endpoint.Method, endpoint.Path("not-an-id"), content);
                answer.AssertShape(HttpStatusCode.BadRequest);
                Assert.Contains(answer.FieldErrors(), e => e.Field == parameter.Name);
            }

            // a NUL character, which only the database would refuse, is a wrong value for a text and for a number
            foreach (var parameter in endpoint.Query)
            {
                var answer = await ProbeAsync(api.Client, endpoint.Method, $"{endpoint.Path(UnknownId)}?{parameter.Name}=a%00b");
                answer.AssertShape(HttpStatusCode.BadRequest);
                Assert.Equal([parameter.Name], answer.FieldErrors().Select(e => e.Field));
            }
        }
    }

    [Fact]
    public async Task A_body_that_is_not_the_one_of_the_endpoint_is_answered_in_the_shape_with_every_field_that_is_wrong()
    {
        foreach (var endpoint in Endpoints().Where(e => e.Body is not null))
        {
            var path = endpoint.Path(UnknownId);

            foreach (var body in new[] { "", "not json", "[]", "null", "{\"" })
            {
                (await ProbeAsync(api.Client, endpoint.Method, path, Json(body))).AssertShape(HttpStatusCode.BadRequest);
            }

            (await ProbeAsync(api.Client, endpoint.Method, path, new StringContent("x", Encoding.UTF8, "text/plain")))
                .AssertShape(HttpStatusCode.UnsupportedMediaType);
            await ProbeAsync(api.Client, endpoint.Method, path, Json("{}"));

            // no field accepts an object: every one of them is told, together
            var allWrong = await ProbeAsync(api.Client, endpoint.Method, path,
                Json("{" + string.Join(",", endpoint.Fields.Select(f => $"\"{f}\":{{}}")) + "}"));
            Assert.Equal(HttpStatusCode.BadRequest, allWrong.Status);
            Assert.Equal(endpoint.Fields.Order(), allWrong.FieldErrors().Select(e => e.Field).Order());

            // a NUL character is text for JSON and is refused by the database: the field is told before
            foreach (var field in endpoint.Fields)
            {
                var answer = await ProbeAsync(api.Client, endpoint.Method, path, Json($"{{\"{field}\":\"a\\u0000b\"}}"));
                Assert.Contains(answer.FieldErrors(), e => e.Field == field);
            }
        }
    }

    [Fact]
    public async Task An_upload_with_no_file_or_with_a_file_that_is_not_a_photo_is_answered_in_the_shape()
    {
        foreach (var endpoint in Endpoints().Where(e => e.TakesAFile))
        {
            var driver = await api.Client.SignUpDriverAsync();
            var path = endpoint.Path(driver.Id.ToString());

            using var empty = new MultipartFormDataContent { { new StringContent("x"), "other" } };
            using var text = new MultipartFormDataContent { { new ByteArrayContent([1, 2, 3]), "file", "photo.txt" } };

            Assert.Equal(["file"], (await ProbeAsync(api.Client, endpoint.Method, path, empty)).FieldErrors().Select(e => e.Field));
            Assert.Equal(["file"], (await ProbeAsync(api.Client, endpoint.Method, path, text)).FieldErrors().Select(e => e.Field));
            (await ProbeAsync(api.Client, endpoint.Method, path, Json("{}"))).AssertShape(HttpStatusCode.UnsupportedMediaType);
        }
    }

    [Fact]
    public async Task With_the_database_unreachable_no_endpoint_tells_anything_internal()
    {
        await using var host = api.NewHost(b => b
            .UseSetting("ConnectionStrings:DefaultConnection", "Host=127.0.0.1;Port=1;Database=hidden;Username=hidden;Timeout=2"));
        using var client = host.CreateClient();
        var failures = 0;

        foreach (var endpoint in Endpoints().Where(e => e.Body is null && !e.TakesAFile))
        {
            var answer = await ProbeAsync(client, endpoint.Method, endpoint.Path(UnknownId));
            if (answer.Status == HttpStatusCode.InternalServerError) failures++;
        }

        Assert.True(failures > 0, "no endpoint reached the database");
    }

    [Fact]
    public async Task A_client_over_the_limit_is_answered_429_by_every_endpoint()
    {
        await using var host = api.NewHost(b => b.UseSetting("RateLimit:PermitsPerMinute", "1"));
        using var client = host.CreateClient();
        await ProbeAsync(client, "GET", "/api/rentals/plans");

        foreach (var endpoint in Endpoints())
        {
            (await ProbeAsync(client, endpoint.Method, endpoint.Path(UnknownId))).AssertShape(HttpStatusCode.TooManyRequests);
        }
    }

    [Fact]
    public async Task A_body_over_the_limit_is_answered_413_by_every_endpoint_that_takes_one()
    {
        foreach (var endpoint in Endpoints().Where(e => e.Body is not null || e.TakesAFile))
        {
            using var content = Json(new string(' ', endpoint.TakesAFile ? 6 * 1024 * 1024 : 64 * 1024 + 1));
            using var response = await api.Client.SendAsync(
                new HttpRequestMessage(new HttpMethod(endpoint.Method), endpoint.Path(UnknownId)) { Content = content }, TestContext.Current.CancellationToken);

            (await Answer.FromAsync(response)).AssertShape(HttpStatusCode.RequestEntityTooLarge);
        }
    }

    /// <summary>Each status is one the API answers: the tests of this class and of the rules prove them.</summary>
    [Theory]
    [InlineData("/api/admin/motorcycles", "get", "200,400,401,403,429")]
    [InlineData("/api/admin/motorcycles", "post", "201,400,401,403,409,413,415,429")]
    [InlineData("/api/admin/motorcycles/{id}", "get", "200,400,401,403,404,429")]
    [InlineData("/api/admin/motorcycles/{id}/plate", "put", "200,400,401,403,404,409,413,415,429")]
    [InlineData("/api/admin/motorcycles/{id}", "delete", "200,400,401,403,404,409,429")]
    [InlineData("/api/admin/notifications", "get", "200,400,401,403,429")]
    [InlineData("/api/motorcycles/available", "get", "200,400,401,403,429")]
    [InlineData("/api/drivers/me", "get", "200,401,403,404,429")]
    [InlineData("/api/drivers/{id}", "get", "200,400,401,403,404,429")]
    [InlineData("/api/drivers/by-identifier/{identifier}", "get", "200,401,403,404,429")]
    [InlineData("/api/drivers", "post", "201,400,401,403,409,413,415,429")]
    [InlineData("/api/drivers/{id}/cnh-image", "post", "200,400,401,403,404,409,413,415,429")]
    [InlineData("/api/drivers/{id}/cnh-image", "get", "200,400,401,403,404,429")]
    [InlineData("/api/rentals/plans", "get", "200,429")]
    [InlineData("/api/rentals/{id}", "get", "200,400,401,403,404,429")]
    [InlineData("/api/rentals/driver/{driverId}", "get", "200,400,401,403,404,429")]
    [InlineData("/api/rentals", "post", "201,400,401,403,404,409,413,415,422,429")]
    [InlineData("/api/rentals/{id}/simulate-return", "post", "200,400,401,403,404,409,413,415,429")]
    [InlineData("/api/rentals/{id}/return", "post", "200,400,401,403,404,409,413,415,422,429")]
    public async Task The_document_of_the_API_states_the_status_codes_of_each_operation(string path, string method, string codes)
    {
        await using var host = api.NewHost(b => b.UseSetting("Swagger:Enabled", "true"));
        using var client = host.CreateClient();

        var document = await client.ReadAsync("/swagger/v1/swagger.json");

        var responses = document.Body.GetProperty("paths").GetProperty(path).GetProperty(method).GetProperty("responses");
        Assert.Equal(codes, string.Join(",", responses.EnumerateObject().Select(r => r.Name).Order(StringComparer.Ordinal)));
    }
}
