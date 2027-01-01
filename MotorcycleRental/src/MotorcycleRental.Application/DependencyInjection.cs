using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MotorcycleRental.Application.Interfaces;
using MotorcycleRental.Application.Notifications;
using MotorcycleRental.Application.Outbox;
using MotorcycleRental.Application.Payments;
using MotorcycleRental.Application.Services;
using MotorcycleRental.Application.Validators;

namespace MotorcycleRental.Application
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddApplication(this IServiceCollection services)
        {
            // The clock: the system one, unless the host registered another before
            services.TryAddSingleton(TimeProvider.System);

            // Registrar Services
            services.AddScoped<IMotorcycleService, MotorcycleService>();
            services.AddScoped<IDriverService, DriverService>();
            services.AddScoped<IRentalService, RentalService>();
            services.AddScoped<INotificationService, NotificationService>();
            services.AddScoped<OutboxStateReader>();
            services.AddScoped<PaymentStateReader>();

            // Handlers of events, and their settings unless the host registered others
            services.AddScoped<IMotorcycleCreatedHandler, MotorcycleCreatedHandler>();
            services.TryAddSingleton(new MotorcycleNotificationSettings(MotorcycleNotificationSettings.DefaultCutoffYear));

            // Registrar Validators - usando uma classe concreta do assembly
            services.AddValidatorsFromAssemblyContaining<CreateMotorcycleRequestValidator>();

            return services;
        }
    }
}
