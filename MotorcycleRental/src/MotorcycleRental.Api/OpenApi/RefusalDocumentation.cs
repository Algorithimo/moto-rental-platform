using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace MotorcycleRental.Api.OpenApi
{
    /// <summary>
    /// The refusals of every operation: the ones given before any code of the operation runs (the limits and the type of
    /// the content), and the one shape of them all (ADR 0007). An action declares only the refusals of its own.
    /// </summary>
    public sealed class RefusalDocumentation : IOperationFilter
    {
        private const string MediaType = "application/problem+json";

        public void Apply(OpenApiOperation operation, OperationFilterContext context)
        {
            var responses = operation.Responses ??= [];

#pragma warning disable CA1305 // a status code is the same digits in any culture
            void Add(int status, string description) => responses.TryAdd(status.ToString(), new OpenApiResponse { Description = description });
#pragma warning restore CA1305

            Add(StatusCodes.Status429TooManyRequests, "Too many requests from this address: Retry-After says in how many seconds to try again.");
            if (operation.RequestBody is { Content: { } content })
            {
                Add(StatusCodes.Status413PayloadTooLarge, "The body is larger than {{maxJsonSize}}.");
                Add(StatusCodes.Status415UnsupportedMediaType, $"The body is not {content.Keys.First()}.");
            }

            foreach (var (status, response) in responses.Where(r => r.Key[0] is '4' or '5'))
            {
                var shape = status == "400" ? typeof(RequestProblem) : typeof(Problem);
                ((OpenApiResponse)response).Content = new Dictionary<string, OpenApiMediaType>
                {
                    [MediaType] = new OpenApiMediaType { Schema = context.SchemaGenerator.GenerateSchema(shape, context.SchemaRepository) }
                };
            }
        }
    }
}
