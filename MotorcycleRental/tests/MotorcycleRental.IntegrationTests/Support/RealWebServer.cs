using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>The one way for a test to run the API on the real web server.</summary>
public static class RealWebServer
{
    // The options and not UseKestrel(port): the number is lost on a host of NewHost, which then listens on 5000 (#262)
    public static WebApplicationFactory<Program> OnTheWebServer(this WebApplicationFactory<Program> host)
    {
        host.UseKestrel(options => options.Listen(IPAddress.Loopback, 0));
        return host;
    }
}
