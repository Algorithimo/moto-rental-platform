using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.Application.Payments;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Infrastructure.Payments;
using MotorcycleRental.Infrastructure.Telemetry;
using MotorcycleRental.UnitTests.Support;
using OpenTelemetry;
using OpenTelemetry.Trace;

namespace MotorcycleRental.UnitTests.Infrastructure;

/// <summary>The loop that asks for the charges: how long it waits, and that one charge or one failure does not stop it.</summary>
public sealed class ChargeRequesterServiceTests : IAsyncDisposable
{
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly ProviderOfTheTest _provider = new();
    private readonly InstantDelays _clock = new();
    private readonly RecordingLogger<ChargeRequesterService> _log = new();
    private ServiceProvider? _services;

    private ChargeRequesterService Service(PaymentSettings settings)
    {
        _services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<TimeProvider>(_clock)
            .AddSingleton<IUnitOfWork>(_unitOfWork)
            .AddSingleton<IPaymentProvider>(_provider)
            .AddSingleton(settings)
            .AddScoped<ChargeRequester>()
            .BuildServiceProvider();
        return new ChargeRequesterService(_services.GetRequiredService<IServiceScopeFactory>(), settings, _clock, _log);
    }

    private static PaymentSettings WithAProvider(int batchSize = 10) => new() { Url = new Uri("http://provider.test"), BatchSize = batchSize };

    public ValueTask DisposeAsync() => _services?.DisposeAsync() ?? ValueTask.CompletedTask;

    private static ClaimedCharge Charge() => new(Guid.NewGuid(), 21000, 1, DateTime.UtcNow.AddSeconds(15));

    private static Task Soon(Task task) => task.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);

    private async Task UntilRecordedAsync(int records)
    {
        while (true)
        {
            lock (_unitOfWork.Payments.Recorded) if (_unitOfWork.Payments.Recorded.Count >= records) return;
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task With_no_provider_it_warns_once_and_asks_for_nothing()
    {
        _unitOfWork.Payments.Due.Enqueue([Charge()]);
        using var service = Service(new PaymentSettings());

        await service.StartAsync(TestContext.Current.CancellationToken);
        await Soon(service.ExecuteTask!);

        var entry = Assert.Single(_log.Entries);
        Assert.Equal((LogLevel.Warning, "No payment provider is configured (Payments:Provider): the charges wait"), (entry.Level, entry.Text));
        Assert.Empty(_unitOfWork.Payments.Claims);
    }

    [Fact]
    public async Task While_the_database_fails_the_loop_goes_on_and_then_asks()
    {
        for (var i = 0; i < 2; i++) _unitOfWork.Payments.NextClaimsFailWith.Enqueue(new TimeoutException("The database did not answer"));
        var charge = Charge();
        _unitOfWork.Payments.Due.Enqueue([charge]);
        TimeSpan[] waits = [];
        _provider.Answer = (_, _) =>
        {
            lock (_clock.Waits) waits = [.. _clock.Waits];
            return Task.FromResult(ProviderOfTheTest.Accepted);
        };
        using var service = Service(WithAProvider());

        await service.StartAsync(TestContext.Current.CancellationToken);
        await Soon(UntilRecordedAsync(1));
        await service.StopAsync(TestContext.Current.CancellationToken);

        Assert.Equal([TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5)], waits);
        Assert.Equal(charge.RentalId, Assert.Single(_unitOfWork.Payments.Recorded).RentalId);
        Assert.Equal([LogLevel.Error, LogLevel.Error], _log.Entries.Select(e => e.Level));
    }

    [Fact]
    public async Task While_the_batches_are_full_the_next_one_is_asked_for_without_waiting()
    {
        _unitOfWork.Payments.Due.Enqueue([Charge(), Charge()]);
        _unitOfWork.Payments.Due.Enqueue([Charge()]);
        var waitsBeforeTheLast = -1;
        var asked = 0;
        _provider.Answer = (_, _) =>
        {
            if (Interlocked.Increment(ref asked) == 3) lock (_clock.Waits) waitsBeforeTheLast = _clock.Waits.Count;
            return Task.FromResult(ProviderOfTheTest.Accepted);
        };
        using var service = Service(WithAProvider(batchSize: 2));

        await service.StartAsync(TestContext.Current.CancellationToken);
        await Soon(UntilRecordedAsync(3));
        await service.StopAsync(TestContext.Current.CancellationToken);

        Assert.Equal(0, waitsBeforeTheLast);
    }

    [Fact]
    public async Task A_charge_that_cannot_be_recorded_does_not_stop_the_others()
    {
        var (lost, beside, later) = (Charge(), Charge(), Charge());
        _unitOfWork.Payments.RecordFailsFor = lost.RentalId;
        _unitOfWork.Payments.Due.Enqueue([lost, beside]);
        _unitOfWork.Payments.Due.Enqueue([later]);
        using var service = Service(WithAProvider());

        await service.StartAsync(TestContext.Current.CancellationToken);
        await Soon(UntilRecordedAsync(2));
        await service.StopAsync(TestContext.Current.CancellationToken);

        Assert.Equal([beside.RentalId, later.RentalId], _unitOfWork.Payments.Recorded.Select(r => r.RentalId));
        var entry = Assert.Single(_log.Entries);
        Assert.Equal((LogLevel.Error, $"The answer about the charge of rental {lost.RentalId} could not be recorded; it is asked for again"), (entry.Level, entry.Text));
    }

    [Fact]
    public async Task Each_charge_is_asked_in_a_trace_of_its_own_and_what_is_written_of_it_has_that_trace()
    {
        using var telemetry = Sdk.CreateTracerProviderBuilder()
            .SetSampler(TraceStart.NewSampler()).AddSource("MotorcycleRental.Charges").Build();
        var (lost, beside) = (Charge(), Charge());
        _unitOfWork.Payments.RecordFailsFor = lost.RentalId;
        _unitOfWork.Payments.Due.Enqueue([lost, beside]);
        var inside = new ConcurrentDictionary<Guid, Activity?>();
        _provider.Answer = async (rental, _) =>
        {
            inside[rental] = Activity.Current;
            // both are in the middle of their call at once
            await Task.Yield();
            return ProviderOfTheTest.Accepted;
        };
        using var service = Service(WithAProvider());

        await service.StartAsync(TestContext.Current.CancellationToken);
        await Soon(UntilRecordedAsync(1));
        await service.StopAsync(TestContext.Current.CancellationToken);

        var spans = new[] { inside[lost.RentalId]!, inside[beside.RentalId]! };
        Assert.All(spans, span => Assert.Equal(("ask for charge", default(ActivitySpanId), true), (span.DisplayName, span.ParentSpanId, span.Recorded)));
        Assert.NotEqual(spans[0].TraceId, spans[1].TraceId);
        // The line about the answer that could not be recorded
        Assert.Equal(spans[0].TraceId, Assert.Single(_log.Traces));
    }

    [Fact]
    public async Task Told_to_stop_during_a_call_it_records_nothing_and_an_answer_already_received_is_recorded()
    {
        var (interrupted, answered) = (Charge(), Charge());
        _unitOfWork.Payments.Due.Enqueue([interrupted, answered]);
        var bothAsked = new CountdownEvent(2);
        _provider.Answer = async (rental, stopping) =>
        {
            bothAsked.Signal();
            var stopped = Task.Delay(Timeout.Infinite, stopping);
            if (rental == interrupted.RentalId) await stopped;
            else await stopped.ContinueWith(_ => { }, TaskScheduler.Default);
            return ProviderOfTheTest.Accepted;
        };
        using var service = Service(WithAProvider());

        await service.StartAsync(TestContext.Current.CancellationToken);
        await Soon(Task.Run(bothAsked.Wait, TestContext.Current.CancellationToken));
        await Soon(service.StopAsync(TestContext.Current.CancellationToken));

        Assert.Equal(answered.RentalId, Assert.Single(_unitOfWork.Payments.Recorded).RentalId);
        Assert.Empty(_log.Entries);
    }

    [Fact]
    public async Task One_charge_with_no_answer_does_not_hold_the_others_of_its_round()
    {
        var (silent, other) = (Charge(), Charge());
        _unitOfWork.Payments.Due.Enqueue([silent, other]);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _provider.Answer = async (rental, _) =>
        {
            if (rental == silent.RentalId) await release.Task;
            return ProviderOfTheTest.Accepted;
        };
        using var service = Service(WithAProvider());

        await service.StartAsync(TestContext.Current.CancellationToken);
        await Soon(UntilRecordedAsync(1));

        Assert.Equal(other.RentalId, Assert.Single(_unitOfWork.Payments.Recorded).RentalId);
        release.SetResult();
        await Soon(UntilRecordedAsync(2));
        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    private sealed class ProviderOfTheTest : IPaymentProvider
    {
        public static readonly ChargeAnswer Accepted = new(ChargeOutcome.Accepted, "answered 201");

        public Func<Guid, CancellationToken, Task<ChargeAnswer>> Answer { get; set; } = (_, _) => Task.FromResult(Accepted);

        public Task<ChargeAnswer> AskAsync(Guid rentalId, long amountInCents, CancellationToken cancellationToken) => Answer(rentalId, cancellationToken);
    }
}
