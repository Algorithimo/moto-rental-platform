using System.Diagnostics;
using MotorcycleRental.Infrastructure.Telemetry;
using OpenTelemetry.Trace;

namespace MotorcycleRental.UnitTests.Infrastructure;

/// <summary>What begins a trace (#41): the worker looks at the database each second, and each look would be one.</summary>
public class TraceStartTests
{
    [Theory]
    [InlineData("Microsoft.AspNetCore.Hosting.HttpRequestIn", ActivityKind.Server, SamplingDecision.RecordAndSample)]
    [InlineData("System.Net.Http.HttpRequestOut", ActivityKind.Client, SamplingDecision.RecordAndSample)]
    [InlineData("send MotorcycleCreatedEvent", ActivityKind.Producer, SamplingDecision.RecordAndSample)]
    [InlineData("process MotorcycleCreatedEvent", ActivityKind.Consumer, SamplingDecision.RecordAndSample)]
    [InlineData("ask for charge", ActivityKind.Internal, SamplingDecision.RecordAndSample)]
    [InlineData("postgresql", ActivityKind.Client, SamplingDecision.Drop)]
    [InlineData("CONNECT motorcycle_rental", ActivityKind.Client, SamplingDecision.Drop)]
    public void With_no_parent_a_request_a_call_an_event_and_a_charge_begin_a_trace_and_a_command_of_the_database_does_not(string name, ActivityKind kind, SamplingDecision expected) =>
        Assert.Equal(expected, Decision(default, name, kind));

    [Theory]
    [InlineData(ActivityTraceFlags.Recorded, SamplingDecision.RecordAndSample)]
    [InlineData(ActivityTraceFlags.None, SamplingDecision.Drop)]
    public void With_a_parent_everything_does_as_the_parent(ActivityTraceFlags parent, SamplingDecision expected)
    {
        var context = new ActivityContext(ActivityTraceId.CreateRandom(), ActivitySpanId.CreateRandom(), parent);

        Assert.Equal(expected, Decision(context, "postgresql", ActivityKind.Client));
        Assert.Equal(expected, Decision(context, "System.Net.Http.HttpRequestOut", ActivityKind.Client));
    }

    private static SamplingDecision Decision(ActivityContext parent, string name, ActivityKind kind) =>
        TraceStart.NewSampler().ShouldSample(new SamplingParameters(parent, ActivityTraceId.CreateRandom(), name, kind)).Decision;
}
