using System.Diagnostics;
using MotorcycleRental.Application.Outbox;
using MotorcycleRental.Domain.Events;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>What the row of an event keeps besides the event (#42).</summary>
public class StoredEventsTests
{
    private static OutboxMessage Stored() => new MotorcycleCreatedEvent(Guid.NewGuid(), "MOTO-001", 2024, "Model A", "ABC1D23").ToOutboxMessage();

    [Theory]
    [InlineData(ActivityTraceFlags.Recorded, "00-0af7651916cd43dd8448eb211c80319c-{0}-01")]
    [InlineData(ActivityTraceFlags.None, "00-0af7651916cd43dd8448eb211c80319c-{0}-00")]
    public void An_event_keeps_the_trace_of_who_stored_it(ActivityTraceFlags flags, string expected)
    {
        using var request = new Activity("request")
            .SetParentId(ActivityTraceId.CreateFromString("0af7651916cd43dd8448eb211c80319c"), ActivitySpanId.CreateFromString("b7ad6b7169203331"), flags)
            .Start();
        request.ActivityTraceFlags = flags;

        Assert.Equal(string.Format(null, expected, request.SpanId), Stored().TraceParent);
    }

    [Fact]
    public void With_no_trace_or_with_one_of_another_format_nothing_is_kept()
    {
        Assert.Null(Stored().TraceParent);

        using var other = new Activity("request").SetIdFormat(ActivityIdFormat.Hierarchical).Start();

        Assert.Null(Stored().TraceParent);
    }
}
