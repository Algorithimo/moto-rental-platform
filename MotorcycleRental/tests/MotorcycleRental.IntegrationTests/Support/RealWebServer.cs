using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>The one way for a test to run the API, or a receiver of its own, on the real web server.</summary>
public static class RealWebServer
{
    // The options and not UseKestrel(port): the number is lost on a host of NewHost, which then listens on 5000 (#262)
    public static WebApplicationFactory<Program> OnTheWebServer(this WebApplicationFactory<Program> host)
    {
        host.UseKestrel(options => options.Listen(IPAddress.Loopback, 0));
        return host;
    }

    /// <summary>A server that answers what the test says. A port of 0 is a free one; another is the one that such a server had before.</summary>
    public static async Task<WebApplication> StartAsync(RequestDelegate answer, int port = 0)
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.WebHost.UseKestrelCore().UseKestrel(options => options.Listen(IPAddress.Loopback, port));
        var app = builder.Build();
        app.Run(answer);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }
}
