using MotorcycleRental.Api.Idempotency;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Domain.Enums;

namespace MotorcycleRental.Api.OpenApi
{
    /// <summary>
    /// The document the API publishes, for a reader who has nothing else (#133). The descriptions are the comments of the
    /// actions, of the requests and answers and of the enumerations. What is written there as {{name}} is filled in by
    /// <see cref="DocumentFacts"/>; any other number is text, to change together with the rule it tells.
    /// </summary>
    public static class ApiDocument
    {
        private const string Overview = """
            Rents motorcycles to delivery drivers: the administrator registers motorcycles, a driver signs up, rents one by a plan and returns it.

            ## From the first motorcycle to the return
            1. `POST /api/admin/motorcycles` registers a motorcycle.
            2. `POST /api/drivers` signs up who signed in as a driver. The answer has the id of the driver; `GET /api/drivers/me` finds it again.
            3. `POST /api/drivers/{id}/cnh-image` sends the photo of the driving licence, required to rent.
            4. `GET /api/motorcycles/available` lists the motorcycles that can be rented, and `GET /api/rentals/plans` the plans with their prices.
            5. `POST /api/rentals` rents a motorcycle, from the next day on. The answer has the id of the rental.
            6. `POST /api/rentals/{id}/simulate-return` tells what a return on a day would cost.
            7. `POST /api/rentals/{id}/return` returns the motorcycle and closes the rental.
            8. `GET /api/admin/notifications` lists what was recorded about the motorcycles of the year {{notifiedYear}}. A separate process stores it, and it is listed only after that: where that process does not run, it does not appear.

            ## What every operation has in common
            - An operation with a lock asks for a token of the identity provider, in the header `Authorization: Bearer <token>`, and says which role may call it. The ones with no lock are public.
            - A success is JSON with the result in `data`.
            - A refusal is problem details (`application/problem+json`): `errors` has what is wrong in each field, `detail` has what is not about a field. An unexpected failure is answered 500 in the same shape.
            - A date in a request is a day, as yyyy-MM-dd. One sent with an offset is read as the day it is in the time zone {{businessTimeZone}}, the one in which the days of the business are counted. One that ends in "Z" is read as the day written.
            - An amount is in Brazilian reais (R$).
            - A JSON body has at most {{maxJsonSize}}.
            """;

        public static IServiceCollection AddApiDocument(this IServiceCollection services)
        {
            services.AddEndpointsApiExplorer();
            return services.AddSwaggerGen(options =>
            {
                options.SwaggerDoc("v1", new()
                {
                    Title = "Motorcycle Rental API",
                    Version = "v1",
                    Description = Overview,
                    Contact = new()
                    {
                        Name = "Development Team",
                        Email = "dev@motorcyclerental.com"
                    }
                });

                options.IncludeXmlComments(typeof(ApiDocument).Assembly);
                options.IncludeXmlComments(typeof(ApiResponse<>).Assembly);
                options.IncludeXmlComments(typeof(RentalPlan).Assembly);
                // a field whose type is described elsewhere keeps the description of its own
                options.UseAllOfToExtendReferenceSchemas();

                options.SchemaFilter<RequestFields>();
                options.RequestBodyFilter<RequestFields>();

                // after the comments, in this order: each adds to the answers of the one before, and the last fills in all the texts
                options.OperationFilter<IdempotencyDocumentation>();
                options.OperationFilter<SignInDocumentation>();
                options.OperationFilter<RefusalDocumentation>();
                options.DocumentFilter<SignInDocumentation>();
                options.DocumentFilter<DocumentFacts>();
            });
        }
    }
}
