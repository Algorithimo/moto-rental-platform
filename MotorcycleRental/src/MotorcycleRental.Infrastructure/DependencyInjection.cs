using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.Application.Notifications;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.Infrastructure.Messaging;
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

            // Repositories
            services.AddScoped<IMotorcycleRepository, MotorcycleRepository>();
            services.AddScoped<IDriverRepository, DriverRepository>();
            services.AddScoped<IRentalRepository, RentalRepository>();
            services.AddScoped<IMotorcycleEventRepository, MotorcycleEventRepository>();

            // Which year produces a notification
            services.AddSingleton(new MotorcycleNotificationSettings(
                configuration.GetValue(MotorcycleNotificationSettings.CutoffYearKey, MotorcycleNotificationSettings.DefaultCutoffYear)));

            // RabbitMQ Configuration
            services.Configure<RabbitMQOptions>(
                configuration.GetSection("RabbitMQ"));

            // Messaging - Usar RabbitMQ se configurado, senão usar temporário
            // The provider is chosen by the setting "Messaging:Provider" (None or RabbitMQ), not by a host name
            switch (MessagingProviderSetting.Read(configuration))
            {
                case MessagingProvider.RabbitMQ:
                    services.AddSingleton<IMessagePublisher, RabbitMQPublisher>();
                    services.AddSingleton<RabbitMQConnectionProbe>();
                    break;
                default:
                    services.AddSingleton<IMessagePublisher, TempMessagePublisher>();
                    break;
            }

            // Storage (temporário)
            services.AddScoped<IStorageService, TempStorageService>();
            
            // Retry Pollicy
            services.AddScoped<IRetryService, RetryService>();

            return services;
        }

        /// <summary>
        /// The consumer of the events of the platform. Only the worker calls this: the API publishes and never reads.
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
                    throw new InvalidOperationException(
                        $"The worker reads events from a broker, and the setting {MessagingProviderSetting.Key} names none. Set it to RabbitMQ.");
            }

            return services;
        }
    }
}