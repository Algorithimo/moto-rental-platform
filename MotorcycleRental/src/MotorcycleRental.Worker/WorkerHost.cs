using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using MotorcycleRental.Application;
using MotorcycleRental.Infrastructure;
using MotorcycleRental.Infrastructure.Telemetry;

namespace MotorcycleRental.Worker
{
    public static class WorkerHost
    {
        /// <summary>
        /// The host of the worker: the application and the infrastructure of the API, plus the consumer of events,
        /// the dispatcher that sends the events the API stored in the outbox, and what asks for the charges.
        /// A test adds its own settings through <paramref name="configure"/>, before anything reads them.
        /// </summary>
        public static HostApplicationBuilder CreateBuilder(string[] args, Action<IConfigurationBuilder>? configure = null)
        {
            var builder = Host.CreateApplicationBuilder(args);
            configure?.Invoke(builder.Configuration);

            builder.Services.AddTelemetry(builder.Configuration, "moto-rental-worker");
            builder.Services.AddInfrastructure(builder.Configuration);
            builder.Services.AddApplication();
            builder.Services.AddMotorcycleEventConsumer(builder.Configuration);
            builder.Services.AddOutboxDispatcher(builder.Configuration);
            builder.Services.AddChargeRequester(builder.Configuration);

            return builder;
        }
    }
}
