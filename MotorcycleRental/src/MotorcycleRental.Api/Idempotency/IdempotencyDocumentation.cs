using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace MotorcycleRental.Api.Idempotency
{
    /// <summary>Describes the header and its answers in the document of the API, on the endpoints that take it.</summary>
    public class IdempotencyDocumentation : IOperationFilter
    {
        public void Apply(OpenApiOperation operation, OperationFilterContext context)
        {
            if (!context.ApiDescription.ActionDescriptor.EndpointMetadata.OfType<IdempotentAttribute>().Any()) return;

            operation.Parameters ??= [];
            operation.Parameters.Add(new OpenApiParameter
            {
                Name = IdempotencyKey.Header,
                In = ParameterLocation.Header,
                Required = false,
                Description = "Optional. A value made by the client, new for each operation (a UUID, for example). When the same request "
                    + "is sent again with the same key, the operation is not applied again: the answer is the first one, with the header "
                    + $"{IdempotencyMiddleware.ReplayedHeader}: true. Refusals (4xx) are repeated too: use a new key to try again after correcting the cause.",
                Schema = new OpenApiSchema { Type = JsonSchemaType.String, MinLength = 1, MaxLength = IdempotencyKey.MaxLength }
            });

            // an endpoint may refuse nothing with 409 of its own
            var conflict = operation.Responses?.GetValueOrDefault("409");
            var first = conflict is null ? "The" : $"{conflict.Description} Or the";
            Describe(operation, "409", $"{first} first request with this {IdempotencyKey.Header} is still running: Retry-After says when to try again.");
            Describe(operation, "422", $"The {IdempotencyKey.Header} was already used with another request.");
        }

        private static void Describe(OpenApiOperation operation, string status, string description)
        {
            operation.Responses ??= [];
            operation.Responses.TryAdd(status, new OpenApiResponse());
            operation.Responses[status].Description = description;
        }
    }
}
