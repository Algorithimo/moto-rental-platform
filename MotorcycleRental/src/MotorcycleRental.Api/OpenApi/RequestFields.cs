using System.Text.Json;
using FluentValidation;
using FluentValidation.Validators;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace MotorcycleRental.Api.OpenApi
{
    /// <summary>
    /// Marks what a request cannot miss. The fields of a request are nullable in the code, so that the validator tells all
    /// that is missing at once (ADR 0007); what is required is therefore asked of the validator, and stated only there.
    /// </summary>
    public sealed class RequestFields(IServiceScopeFactory scopes) : ISchemaFilter, IRequestBodyFilter
    {
        public void Apply(IOpenApiSchema schema, SchemaFilterContext context)
        {
            if (schema is not OpenApiSchema { Properties: { } fields } request || context.MemberInfo is not null) return;

            using var scope = scopes.CreateScope();
            if (scope.ServiceProvider.GetService(typeof(IValidator<>).MakeGenericType(context.Type)) is not IValidator validator) return;

            // the API ignores a field it does not know, so the schema of a request does not forbid one
            request.AdditionalPropertiesAllowed = true;

            foreach (var member in validator.CreateDescriptor().GetMembersWithValidators())
            {
                if (!member.Any(rule => rule.Validator is INotNullValidator or INotEmptyValidator)) continue;

                Require(request, JsonNamingPolicy.CamelCase.ConvertName(member.Key));
            }

            // a day, which is what the refusal of another format asks for (AcceptedFormat)
            foreach (var date in fields.Values.OfType<OpenApiSchema>().Where(f => f.Format == "date-time")) date.Format = "date";
        }

        /// <summary>No endpoint takes a body that may be absent, nor a file that may be.</summary>
        public void Apply(IOpenApiRequestBody requestBody, RequestBodyFilterContext context)
        {
            if (requestBody is not OpenApiRequestBody body) return;
            body.Required = true;

            foreach (var file in context.FormParameterDescriptions?.Where(p => p.Type == typeof(IFormFile)) ?? [])
            {
                foreach (var form in body.Content?.Values.Select(c => c.Schema).OfType<OpenApiSchema>() ?? []) Require(form, file.Name);
            }
        }

        private static void Require(OpenApiSchema request, string field)
        {
            request.Required ??= new HashSet<string>();
            request.Required.Add(field);
            if (request.Properties?[field] is OpenApiSchema schema) schema.Type &= ~JsonSchemaType.Null;
        }
    }
}
