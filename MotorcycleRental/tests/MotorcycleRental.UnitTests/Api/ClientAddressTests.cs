using System.Net;
using Microsoft.AspNetCore.Http;
using MotorcycleRental.Api.Limits;

namespace MotorcycleRental.UnitTests.Api;

/// <summary>Which address a request is counted against.</summary>
public class ClientAddressTests
{
    private static string Of(string? connection, params string[] forwardedFor)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = connection is null ? null : IPAddress.Parse(connection);
        if (forwardedFor.Length > 0) context.Request.Headers["X-Forwarded-For"] = forwardedFor;
        return ClientAddress.Of(context);
    }

    [Fact]
    public void With_no_header_the_client_is_the_connection()
    {
        Assert.Equal("10.0.0.1", Of("10.0.0.1"));
    }

    [Fact]
    public void The_rightmost_entry_of_the_header_is_the_client()
    {
        Assert.Equal("203.0.113.1", Of("10.0.0.1", "198.51.100.9, 203.0.113.1"));
    }

    [Fact]
    public void With_the_header_repeated_the_last_value_counts()
    {
        Assert.Equal("203.0.113.2", Of("10.0.0.1", "198.51.100.9", "203.0.113.1, 203.0.113.2"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("203.0.113.1, ")]
    public void A_header_with_a_blank_rightmost_entry_is_not_used(string header)
    {
        Assert.Equal("10.0.0.1", Of("10.0.0.1", header));
    }

    [Fact]
    public void With_neither_header_nor_address_all_requests_count_together()
    {
        Assert.Equal("unknown", Of(null));
    }
}
