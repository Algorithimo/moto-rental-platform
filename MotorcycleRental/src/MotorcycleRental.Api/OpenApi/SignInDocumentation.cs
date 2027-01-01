using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using MotorcycleRental.Api.Security;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace MotorcycleRental.Api.OpenApi
{
    /// <summary>
    /// Who may call each operation and how to sign in on the page. Read from the marks of the endpoint, so an action
    /// does not say it again in its comments. A token can always be pasted; the page of the provider is offered when the
    /// settings give its addresses, which are not in the document of the provider: that one may give the API internal ones.
    /// </summary>
    public sealed class SignInDocumentation(IConfiguration configuration) : IOperationFilter, IDocumentFilter
    {
        /// <summary>The public client of the browser in the provider.</summary>
        public const string Client = "moto-rental-web";

        private const string Token = "token";
        private const string SignIn = "sign-in";

        private readonly string? _authorizationUrl = configuration["Swagger:AuthorizationUrl"];
        private readonly string? _tokenUrl = configuration["Swagger:TokenUrl"];

        private bool OffersTheSignIn => !string.IsNullOrWhiteSpace(_authorizationUrl) && !string.IsNullOrWhiteSpace(_tokenUrl);

        public void Apply(OpenApiDocument swaggerDoc, DocumentFilterContext context)
        {
            swaggerDoc.AddComponent<IOpenApiSecurityScheme>(Token, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "An access token of the identity provider, with nothing before it."
            });

            if (!OffersTheSignIn) return;
            swaggerDoc.AddComponent<IOpenApiSecurityScheme>(SignIn, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.OAuth2,
                Description = "The page of the identity provider asks for the e-mail and the password, and the token is sent by itself.",
                Flows = new OpenApiOAuthFlows
                {
                    AuthorizationCode = new OpenApiOAuthFlow
                    {
                        AuthorizationUrl = new Uri(_authorizationUrl!),
                        TokenUrl = new Uri(_tokenUrl!),
                        Scopes = new Dictionary<string, string>()
                    }
                }
            });
        }

        public void Apply(OpenApiOperation operation, OperationFilterContext context)
        {
            var marks = context.ApiDescription.ActionDescriptor.EndpointMetadata;
            if (marks.OfType<IAllowAnonymous>().Any()) return;

            var who = Policies.WhoMayCall(marks.OfType<IAuthorizeData>().SingleOrDefault()?.Policy);
            operation.Description = $"{operation.Description}\n\nWho may call it: {who}.";

            operation.Responses ??= [];
            operation.Responses.TryAdd("401", new OpenApiResponse { Description = "There is no token, or it is not accepted: sign in again." });
            operation.Responses.TryAdd("403", new OpenApiResponse { Description = $"Who signed in may not call it: only {who}." });

            // one or the other: each is a requirement of its own
            operation.Security = [Asks(Token)];
            if (OffersTheSignIn) operation.Security.Add(Asks(SignIn));

            OpenApiSecurityRequirement Asks(string scheme) => new() { [new OpenApiSecuritySchemeReference(scheme, context.Document)] = [] };
        }
    }
}
