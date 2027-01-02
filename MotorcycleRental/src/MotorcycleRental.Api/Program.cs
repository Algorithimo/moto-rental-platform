// src/MotorcycleRental.Api/Program.cs
using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.Api.Clock;
using MotorcycleRental.Api.Cors;
using MotorcycleRental.Api.Errors;
using MotorcycleRental.Api.Health;
using MotorcycleRental.Api.Idempotency;
using MotorcycleRental.Api.Limits;
using MotorcycleRental.Api.LiveUpdates;
using MotorcycleRental.Api.Middleware;
using MotorcycleRental.Api.OpenApi;
using MotorcycleRental.Api.Requests;
using MotorcycleRental.Api.Security;
using MotorcycleRental.Api.Telemetry;
using MotorcycleRental.Api.Webhooks;
using MotorcycleRental.Application;
using MotorcycleRental.Application.Common;
using MotorcycleRental.Application.Payments;
using MotorcycleRental.Infrastructure;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.Infrastructure.Messaging;
using MotorcycleRental.Infrastructure.Telemetry;
using OpenTelemetry.Trace;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApiControllers();

// Configure Serilog
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.SetMinimumLevel(LogLevel.Information);

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .WriteTo.ConsoleAndFile("logs/motorcycle-rental-.txt")
    .CreateLogger();

builder.Host.UseSerilog();

// The identifier of a request is made here and never taken from who calls
builder.Services.AddSingleton<DistributedContextPropagator, NoTraceOfTheCaller>();

// Add services to the container
builder.Services.AddApiDocument();

// CORS: only the origins of the setting; none when it is empty, as in the versioned settings
builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsSettings.PolicyName, policy =>
    {
        policy.WithOrigins(CorsSettings.AllowedOrigins(builder.Configuration))
              .AllowAnyMethod()
              .AllowAnyHeader()
              // a browser spends one request of the limit on a preflight: it may keep the answer for this long
              .SetPreflightMaxAge(TimeSpan.FromMinutes(10));
    });
});

// Limits of the public API: requests of each client address in a window, and the size of a body
var limits = LimitSettings.Read(builder.Configuration);
builder.Services.AddSingleton(limits);
builder.Services.AddClientRateLimiter(limits);

// How long the answer of a request with an Idempotency-Key is kept
builder.Services.AddSingleton(IdempotencySettings.Read(builder.Configuration));

// The clock of the machine, read in the time zone of the business: "today" is the day there, wherever this runs
builder.Services.AddSingleton<TimeProvider>(new BusinessClock(TimeProvider.System, BusinessTimeZoneSetting.Read(builder.Configuration)));

// Who calls: a token of the identity provider. After the clock, because it brings the one of the system where none is registered
builder.Services.AddTokenAuthentication();
builder.Services.AddPolicies();

// Add custom services
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddPaymentEventReceiver(builder.Configuration);
builder.Services.AddApplication();
builder.Services.AddLiveUpdates(builder.Configuration);

// The traces, sent only when the setting names an address. The requests received are what only the API has; the ones about
// its health are asked by programs, without end. A live connection is one span, with none for what happens inside it
builder.Services.AddTelemetry(builder.Configuration, "moto-rental-api", traces => traces.AddAspNetCoreInstrumentation(options =>
{
    options.Filter = context => !context.Request.Path.StartsWithSegments("/health");
    options.EnableAspNetCoreSignalRSupport = false;
}));

// Health checks: "live" has none (the process answers); "ready" asks what the API needs to do its work
const string ReadyTag = "ready";
var healthChecks = builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database", tags: [ReadyTag]);
if (MessagingProviderSetting.Read(builder.Configuration) == MessagingProvider.RabbitMQ)
{
    healthChecks.AddCheck<BrokerHealthCheck>("broker", tags: [ReadyTag]);
}

var app = builder.Build();

// With no issuer the API stops here, before the migrations touch a database
app.Services.GetRequiredService<AuthenticationSettings>();

// Middleware pipeline
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseMiddleware<ErrorHandlingMiddleware>();
app.UseStatusCodePages(context => ErrorAnswer.From(context.HttpContext.Response.StatusCode).WriteAsync(context.HttpContext));

app.UseHttpsRedirection();
// The CORS middleware answers a preflight and calls nothing after it, so the limit counts it here, first.
// The endpoint is dropped for that: /health is outside the limit, and a preflight to it must not be.
app.UseWhen(CorsSettings.IsPreflight, preflight => preflight
    .Use((context, next) => { context.SetEndpoint(null); return next(context); })
    .UseRateLimiter());
app.UseCors(CorsSettings.PolicyName);
app.UseRateLimiter().Use(RequestLoggingMiddleware.MarkPastTheLimit); // the request log tells a refusal by it
app.UseMiddleware<RequestSizeMiddleware>();

// Swagger is a setting, not an environment: on in Development, off elsewhere unless asked. Before the sign-in, because it is public
if (app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        // Used when the document offers the page of the provider
        options.OAuthClientId(SignInDocumentation.Client);
        options.OAuthUsePkce();
    });
}

app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<IdempotencyMiddleware>();

app.MapControllers();
app.MapLiveUpdates();
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false }).DisableRateLimiting().AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains(ReadyTag) }).AllowAnonymous();
// How late the outbox is, and how the charges are: beside the health addresses, and no part of them
app.MapGet(OutboxStateEndpoint.Path, OutboxStateEndpoint.AnswerAsync).RequireAuthorization(Policies.Administrator).ExcludeFromDescription();
app.MapGet(ChargeStateEndpoint.Path, ChargeStateEndpoint.AnswerAsync).RequireAuthorization(Policies.Administrator).ExcludeFromDescription();

// The events of the payment provider: the signature says who calls, and with no secret to check it the address is not opened
if (app.Services.GetService<WebhookSettings>() is not null)
{
    app.MapPost(PaymentWebhookEndpoint.Path, PaymentWebhookEndpoint.AnswerAsync).AllowAnonymous().ExcludeFromDescription();
}
else
{
    app.Logger.LogWarning("The setting {Setting} is not configured: no payment will be confirmed", WebhookSettings.SecretKey);
}

// The schema comes from the migrations. They run here only when asked (local and Compose);
// where a pipeline applies them, the setting stays off.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
    Log.Information("Database migrations applied at start");
}

app.Run();
