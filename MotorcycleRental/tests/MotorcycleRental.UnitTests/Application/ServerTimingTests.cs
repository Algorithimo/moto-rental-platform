using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging.Abstractions;
using MotorcycleRental.Api.Limits;
using MotorcycleRental.Api.Middleware;

namespace MotorcycleRental.UnitTests.Application;

public class ServerTimingTests
{
    [Fact]
    public async Task The_time_of_the_header_has_a_decimal_point_where_the_machine_writes_a_comma()
    {
        var response = new StartingResponse();
        var context = new DefaultHttpContext();
        context.Features.Set<IHttpResponseFeature>(response);
        var middleware = new RequestLoggingMiddleware(_ => Task.Delay(5), NullLogger<RequestLoggingMiddleware>.Instance,
            new LimitSettings(100, TimeSpan.FromSeconds(60), 1, 1), TimeProvider.System);
        var culture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");
            await middleware.InvokeAsync(context);
            await response.StartAsync();
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }

        Assert.Matches(@"^app;dur=\d+\.\d+$", response.Headers["Server-Timing"].ToString());
    }

    /// <summary>The response of <see cref="DefaultHttpContext"/> never starts; this one starts when told.</summary>
    private sealed class StartingResponse : HttpResponseFeature
    {
        private readonly List<(Func<object, Task> Callback, object State)> _callbacks = [];

        public override void OnStarting(Func<object, Task> callback, object state) => _callbacks.Add((callback, state));

        public async Task StartAsync()
        {
            foreach (var (callback, state) in _callbacks) await callback(state);
        }
    }
}
