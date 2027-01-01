using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MotorcycleRental.Worker;

namespace MotorcycleRental.IntegrationTests;

/// <summary>The worker as a process of its own. What it does with an event is proven by the notification tests.</summary>
public class WorkerTests
{
    [Fact]
    public void The_worker_refuses_to_start_without_a_broker_to_read_from()
    {
        var error = Assert.Throws<InvalidOperationException>(() => WorkerHost.CreateBuilder([], settings =>
            settings.AddInMemoryCollection(new Dictionary<string, string?> { ["Messaging:Provider"] = "None" })));

        Assert.Contains("Messaging:Provider", error.Message);
    }

    [Fact]
    public void The_worker_hosts_the_dispatcher_of_the_outbox_the_consumer_and_the_requester_of_charges()
    {
        using var worker = WorkerHost.CreateBuilder([], settings =>
            settings.AddInMemoryCollection(new Dictionary<string, string?> { ["Messaging:Provider"] = "RabbitMQ" })).Build();

        var hosted = worker.Services.GetServices<IHostedService>().Select(s => s.GetType().Name);

        Assert.Equal(["MotorcycleEventConsumer", "OutboxDispatcherService", "SentEventsRemovalService", "ChargeRequesterService"], hosted);
    }

    [Fact]
    public void A_time_of_removal_of_zero_stops_the_worker_and_names_the_setting()
    {
        var error = Assert.Throws<InvalidOperationException>(() => WorkerHost.CreateBuilder([], settings =>
            settings.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Messaging:Provider"] = "RabbitMQ",
                ["Outbox:RemoveSentAfterDays"] = "0"
            })));

        Assert.Contains("Outbox:RemoveSentAfterDays", error.Message);
    }

    [Fact]
    public void The_worker_knows_nothing_of_the_API_or_of_HTTP()
    {
        var references = typeof(WorkerHost).Assembly.GetReferencedAssemblies().Select(a => a.Name!).ToList();

        Assert.Contains("MotorcycleRental.Application", references);
        Assert.Contains("MotorcycleRental.Infrastructure", references);
        Assert.DoesNotContain(references, name => name == "MotorcycleRental.Api" || name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
    }
}
