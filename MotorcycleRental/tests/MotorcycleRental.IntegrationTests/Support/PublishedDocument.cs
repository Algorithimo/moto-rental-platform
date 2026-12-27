using System.Text.Json;
using Microsoft.AspNetCore.Hosting;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>The document the API publishes, read as a client reads it: over HTTP, following its references.</summary>
public sealed class PublishedDocument(JsonElement root)
{
    public sealed record Operation(string Method, string Path, JsonElement Json)
    {
        public string Name => $"{Method} {Path}";

        public string Description => TextOf(Json, "description");

        public JsonElement? Body => Json.TryGetProperty("requestBody", out var body) ? body : null;

        public IEnumerable<JsonElement> Parameters =>
            Json.TryGetProperty("parameters", out var parameters) ? parameters.EnumerateArray() : [];

        public IEnumerable<(string Status, JsonElement Json)> Responses =>
            Json.GetProperty("responses").EnumerateObject().Select(r => (r.Name, r.Value));
    }

    public static async Task<PublishedDocument> ReadAsync(ApiFixture api, Action<IWebHostBuilder>? configure = null)
    {
        await using var host = api.NewHost(b =>
        {
            b.UseSetting("Swagger:Enabled", "true");
            configure?.Invoke(b);
        });
        using var client = host.CreateClient();

        return new PublishedDocument((await client.ReadAsync("/swagger/v1/swagger.json")).Body);
    }

    public JsonElement Root => root;

    public string Overview => TextOf(root.GetProperty("info"), "description");

    public IReadOnlyList<Operation> Operations { get; } =
        [.. root.GetProperty("paths").EnumerateObject().SelectMany(path => path.Value.EnumerateObject()
            .Select(operation => new Operation(operation.Name.ToUpperInvariant(), path.Name, operation.Value)))];

    public Operation this[string name] => Operations.Single(o => o.Name == name);

    /// <summary>The schemas of the document by name.</summary>
    public IEnumerable<(string Name, JsonElement Json)> Schemas =>
        root.GetProperty("components").GetProperty("schemas").EnumerateObject().Select(s => (s.Name, s.Value));

    /// <summary>The schema itself, when what is given only points to it.</summary>
    public JsonElement Resolve(JsonElement schema)
    {
        if (schema.TryGetProperty("$ref", out var reference))
        {
            var name = reference.GetString()!.Split('/')[^1];
            return Resolve(root.GetProperty("components").GetProperty("schemas").GetProperty(name));
        }

        return schema.TryGetProperty("allOf", out var parts) && parts.GetArrayLength() == 1 ? Resolve(parts[0]) : schema;
    }

    public JsonElement Field(JsonElement schema, string name) => Resolve(schema).GetProperty("properties").GetProperty(name);

    public static string TextOf(JsonElement json, string member) =>
        json.TryGetProperty(member, out var text) ? text.GetString() ?? string.Empty : string.Empty;
}
