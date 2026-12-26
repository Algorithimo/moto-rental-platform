using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using MotorcycleRental.Api.Errors;

namespace MotorcycleRental.Api.Requests
{
    public static class RequestReading
    {
        /// <summary>The controllers, with requests read by <see cref="RequestBodyFormatter"/> and refused by <see cref="ErrorAnswer"/>.</summary>
        public static IServiceCollection AddApiControllers(this IServiceCollection services)
        {
            services
                .AddControllers(options =>
                {
                    // the validators say what is required, with their own messages
                    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
                    options.ModelBindingMessageProvider.SetMissingRequestBodyRequiredValueAccessor(
                        () => "The request has no body: send a JSON object with the fields");
                })
                .AddJsonOptions(options =>
                {
                    // the documented values are names: a number is not one of them
                    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false));
                })
                .ConfigureApiBehaviorOptions(options =>
                {
                    options.InvalidModelStateResponseFactory = ErrorAnswer.From;
                    options.SuppressMapClientErrors = true;
                });

            services.AddOptions<JsonOptions>().Configure<TimeProvider>((json, clock) =>
                json.JsonSerializerOptions.Converters.Add(new SentDateConverter(clock.LocalTimeZone)));

            services.AddOptions<MvcOptions>().Configure<IOptions<JsonOptions>>((mvc, json) =>
            {
                mvc.InputFormatters.Clear();
                mvc.InputFormatters.Add(new RequestBodyFormatter(json.Value.JsonSerializerOptions));
            });

            return services;
        }
    }
}
