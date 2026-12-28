using System.Buffers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using FluentValidation;
using Microsoft.AspNetCore.Mvc.Formatters;
using MotorcycleRental.Api.Errors;

namespace MotorcycleRental.Api.Requests
{
    /// <summary>
    /// Reads the JSON object of a request field by field, so that one field in a wrong format does not hide the others:
    /// what could be read goes through the validator of the request, and every mistake is reported together. The reader
    /// of the framework stops at the first field and answers with the name of the class and the position in the body.
    /// </summary>
    public sealed class RequestBodyFormatter : TextInputFormatter
    {
        private const string NotJson = "The body is not valid JSON: send a JSON object with the fields";
        private const string NotAnObject = "The body must be a JSON object, with the fields between { and }";

        private readonly JsonSerializerOptions _options;

        public RequestBodyFormatter(JsonSerializerOptions options)
        {
            _options = options;
            SupportedEncodings.Add(UTF8EncodingWithoutBOM);
            SupportedEncodings.Add(UTF16EncodingLittleEndian);
            SupportedMediaTypes.Add("application/json");
            SupportedMediaTypes.Add("text/json");
            SupportedMediaTypes.Add("application/*+json");
        }

        public override async Task<InputFormatterResult> ReadRequestBodyAsync(InputFormatterContext context, Encoding encoding)
        {
            JsonDocument body;
            try
            {
                body = await ParseAsync(context.HttpContext, encoding);
            }
            catch (JsonException)
            {
                return Refuse(context, string.Empty, NotJson);
            }

            using (body)
            {
                if (body.RootElement.ValueKind != JsonValueKind.Object)
                {
                    return Refuse(context, string.Empty, NotAnObject);
                }

                var unreadable = new Dictionary<string, string>();
                var request = Read(body.RootElement, context.ModelType, unreadable);

                foreach (var (field, message) in unreadable)
                {
                    context.ModelState.TryAddModelError(field, message);
                }

                foreach (var (field, message) in await ValidateAsync(request, context))
                {
                    // a field that could not be read is missing for the validator, and was sent
                    if (!unreadable.ContainsKey(field)) context.ModelState.TryAddModelError(field, message);
                }

                return context.ModelState.ErrorCount > 0 ? InputFormatterResult.Failure() : InputFormatterResult.Success(request);
            }
        }

        private async Task<JsonDocument> ParseAsync(HttpContext http, Encoding encoding)
        {
            var options = new JsonDocumentOptions
            {
                AllowTrailingCommas = _options.AllowTrailingCommas,
                CommentHandling = _options.ReadCommentHandling,
                MaxDepth = _options.MaxDepth
            };

            if (encoding.CodePage == Encoding.UTF8.CodePage)
            {
                return await JsonDocument.ParseAsync(http.Request.Body, options, http.RequestAborted);
            }

            await using var utf8 = Encoding.CreateTranscodingStream(http.Request.Body, encoding, Encoding.UTF8, leaveOpen: true);
            return await JsonDocument.ParseAsync(utf8, options, http.RequestAborted);
        }

        /// <summary>The request with the fields that could be read; the others are reported by the documented name of the field.</summary>
        private object Read(JsonElement body, Type type, Dictionary<string, string> unreadable)
        {
            // a property with no setter is no field, even one of the constructor: what is sent for it is ignored
            var known = _options.GetTypeInfo(type).Properties.Where(p => p.Set is not null).ToDictionary(
                p => p.Name, _options.PropertyNameCaseInsensitive ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
            var last = new Dictionary<JsonPropertyInfo, JsonElement>();

            foreach (var sent in body.EnumerateObject())
            {
                // of a field sent twice the last one counts, as in the reader of the framework
                if (known.TryGetValue(NameOf(sent), out var field)) last[field] = sent.Value;
            }

            // an empty object, so each value is converted once, here, and never again to build the request
            var request = JsonSerializer.Deserialize("{}", type, _options)!;

            foreach (var (field, value) in last)
            {
                if (TryConvert(value, field, out var converted)) field.Set!(request, converted);
                else unreadable[field.Name] = AcceptedFormat.Of(field.PropertyType);
            }

            return request;
        }

        /// <summary>The name of a field sent, or nothing when what was sent is not text (half of a character).</summary>
        private static string NameOf(JsonProperty sent)
        {
            try
            {
                return sent.Name;
            }
            catch (InvalidOperationException)
            {
                return string.Empty;
            }
        }

        private bool TryConvert(JsonElement value, JsonPropertyInfo field, out object? converted)
        {
            try
            {
                converted = value.Deserialize(field.PropertyType, _options);

                // the converter reads "A, B" as one value of the enumeration, B; the documented values are single names
                var type = Nullable.GetUnderlyingType(field.PropertyType) ?? field.PropertyType;
                return !type.IsEnum || value.ValueKind == JsonValueKind.Null
                    || Enum.GetNames(type).Contains(value.GetString(), StringComparer.OrdinalIgnoreCase);
            }
            catch (JsonException)
            {
                converted = null;
                return false;
            }
        }

        private static async Task<IEnumerable<(string Field, string Message)>> ValidateAsync(object request, InputFormatterContext context)
        {
            var validator = (IValidator?)context.HttpContext.RequestServices.GetService(typeof(IValidator<>).MakeGenericType(context.ModelType));
            if (validator is null) return [];

            var result = await validator.ValidateAsync(new ValidationContext<object>(request), context.HttpContext.RequestAborted);
            return result.Errors.Select(e => (JsonNamingPolicy.CamelCase.ConvertName(e.PropertyName), e.ErrorMessage));
        }

        private static InputFormatterResult Refuse(InputFormatterContext context, string field, string message)
        {
            context.ModelState.TryAddModelError(field, message);
            return InputFormatterResult.Failure();
        }
    }
}
