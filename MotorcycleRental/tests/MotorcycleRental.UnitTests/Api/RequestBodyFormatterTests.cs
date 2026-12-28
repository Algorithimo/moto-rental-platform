using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Formatters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.Api.Requests;
using MotorcycleRental.Application.DTOs.Motorcycle;

namespace MotorcycleRental.UnitTests.Api;

/// <summary>What the reader of the body does with each field, seen by converters that note what they are asked to read (#212).</summary>
public class RequestBodyFormatterTests
{
    [Theory]
    // each field sent once
    [InlineData("""{"identifier":"M-1","year":2024,"model":"Sport","plate":"ABC1D23"}""",
        "M-1,2024,Sport,ABC1D23")]
    // each field sent three times, all readable
    [InlineData("""{"identifier":"a","year":2020,"model":"b","plate":"c","identifier":"d","year":2021,"model":"e","plate":"f","identifier":"M-1","year":2024,"model":"Sport","plate":"ABC1D23"}""",
        "M-1,2024,Sport,ABC1D23")]
    // year sent three times, the last one unreadable
    [InlineData("""{"identifier":"M-1","year":2020,"year":2021,"year":"abc","model":"Sport","plate":"ABC1D23"}""",
        "M-1,abc,Sport,ABC1D23")]
    // year sent three times, only the last one readable
    [InlineData("""{"identifier":"M-1","year":"abc","year":"def","year":2024,"model":"Sport","plate":"ABC1D23"}""",
        "M-1,2024,Sport,ABC1D23")]
    public async Task Each_field_is_converted_once_and_only_its_last_value(string body, string lastValues)
    {
        var converted = new List<string>();
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
            Converters = { new NotedText(converted), new NotedNumber(converted) }
        };
        var http = new DefaultHttpContext { RequestServices = new ServiceCollection().BuildServiceProvider() };
        http.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        var context = new InputFormatterContext(
            http, string.Empty, new ModelStateDictionary(),
            new EmptyModelMetadataProvider().GetMetadataForType(typeof(CreateMotorcycleRequest)),
            (stream, encoding) => new StreamReader(stream, encoding));

        await new RequestBodyFormatter(options).ReadRequestBodyAsync(context, Encoding.UTF8);

        Assert.Equal(lastValues.Split(',').Order(), converted.Order());
    }

    private sealed class NotedText(List<string> converted) : JsonConverter<string>
    {
        public override string? Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            converted.Add(Encoding.UTF8.GetString(reader.ValueSpan));
            return reader.GetString();
        }

        public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) => writer.WriteStringValue(value);
    }

    private sealed class NotedNumber(List<string> converted) : JsonConverter<int>
    {
        public override int Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            converted.Add(Encoding.UTF8.GetString(reader.ValueSpan));
            return reader.GetInt32();
        }

        public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options) => writer.WriteNumberValue(value);
    }
}
