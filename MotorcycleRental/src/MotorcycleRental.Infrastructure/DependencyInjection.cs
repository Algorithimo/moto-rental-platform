using Azure.Storage.Blobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.Application.Notifications;
using MotorcycleRental.Application.Outbox;
using MotorcycleRental.Application.Payments;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.Infrastructure.Idempotency;
using MotorcycleRental.Infrastructure.Messaging;
using MotorcycleRental.Infrastructure.Payments;
using MotorcycleRental.Infrastructure.Repositories;
using MotorcycleRental.Infrastructure.Services;
using MotorcycleRental.Infrastructure.Storage;

namespace MotorcycleRental.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            // Database
            // How the application signs in is the setting "Database:Authentication" (Password or ManagedIdentity)
            switch (DatabaseAuthenticationSetting.Read(configuration))
            {
                case DatabaseAuthentication.ManagedIdentity:
                    services.AddDbContextSignedInWithManagedIdentity(configuration);
                    break;
                default:
                    services.AddDbContext<AppDbContext>(options =>
                        options.UseNpgsql(
                            configuration.GetConnectionString("DefaultConnection"),
                            b => b.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName)
                        )
                    );
                    break;
            }

            // Unit of Work
            services.AddScoped<IUnitOfWork, UnitOfWork>();

            // The keys of the requests that must not be applied twice
            services.AddScoped<IIdempotencyStore, IdempotencyStore>();

            // Which year produces a notification
            services.AddSingleton(new MotorcycleNotificationSettings(
                configuration.GetValue(MotorcycleNotificationSettings.CutoffYearKey, MotorcycleNotificationSettings.DefaultCutoffYear)));

            // RabbitMQ Configuration
            services.Configure<RabbitMQOptions>(
                configuration.GetSection("RabbitMQ"));

            // The provider is chosen by the setting "Messaging:Provider" (None or RabbitMQ), not by a host name.
            // Nothing here publishes: events are stored in the outbox, and the worker sends them.
            if (MessagingProviderSetting.Read(configuration) == MessagingProvider.RabbitMQ)
            {
                services.AddSingleton<RabbitMQConnectionProbe>();
            }

            // The provider is chosen by the setting "Storage:Provider" (Folder or AzureBlob)
            switch (StorageProviderSetting.Read(configuration))
            {
                case StorageProvider.AzureBlob:
                    // one client for the process: it keeps the connections
                    services.AddSingleton(BlobStorageService.ClientOptions());
                    services.AddSingleton(provider => new BlobContainerClient(
                        configuration[StorageProviderSetting.ConnectionStringKey],
                        BlobStorageService.ContainerName,
                        provider.GetRequiredService<BlobClientOptions>()));
                    services.AddScoped<IStorageService, BlobStorageService>();
                    break;
                default:
                    services.AddScoped<IStorageService, TempStorageService>();
                    break;
            }

            // Retry Pollicy
            services.AddScoped<IRetryService, RetryService>();

            return services;
        }

        /// <summary>
        /// The consumer of the events of the platform. Only the worker calls this.
        /// </summary>
        public static IServiceCollection AddMotorcycleEventConsumer(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            switch (MessagingProviderSetting.Read(configuration))
            {
                case MessagingProvider.RabbitMQ:
                    services.AddHostedService<MotorcycleEventConsumer>();
                    break;
                default:
                    throw NoBroker();
            }

            return services;
        }

        /// <summary>
        /// What sends the events that wait in the outbox. Only the worker calls this: the API stores them and never
        /// talks to a broker.
        /// </summary>
        public static IServiceCollection AddOutboxDispatcher(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            switch (MessagingProviderSetting.Read(configuration))
            {
                case MessagingProvider.RabbitMQ:
                    services.AddSingleton<IMessagePublisher, RabbitMQPublisher>();
                    break;
                default:
                    throw NoBroker();
            }

            services.AddSingleton(OutboxSetting.Read(configuration));
            services.AddScoped<OutboxDispatcher>();
            services.AddHostedService<OutboxDispatcherService>();
            services.AddHostedService<SentEventsRemovalService>();

            return services;
        }

        /// <summary>
        /// What asks the payment provider for the charges of the returned rentals. Only the worker calls this. With no
        /// provider configured the charges wait, and the worker says so.
        /// </summary>
        public static IServiceCollection AddChargeRequester(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            var settings = PaymentSetting.Read(configuration);
            services.AddSingleton(settings);
            if (settings.Url is not null)
            {
                services.AddSingleton<IPaymentProvider, HttpPaymentProvider>();
                services.AddScoped<ChargeRequester>();
            }

            services.AddHostedService<ChargeRequesterService>();

            return services;
        }

        /// <summary>
        /// What receives the events of the payment provider. Only the API calls this. With no secret configured nothing is
        /// registered, and the API opens no address for them.
        /// </summary>
        public static IServiceCollection AddPaymentEventReceiver(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            if (WebhookSetting.Read(configuration) is { } settings)
            {
                services.AddSingleton(settings);
                services.AddSingleton<WebhookVerifier>();
                services.AddScoped<PaymentEventReceiver>();
            }

            return services;
        }

        private static InvalidOperationException NoBroker() => new(
            $"The worker sends and reads events through a broker, and the setting {MessagingProviderSetting.Key} names none. Set it to RabbitMQ.");
    }
}
