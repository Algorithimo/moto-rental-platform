using System.Globalization;
using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.ExternalServices;
using MotorcycleRental.Application.Payments;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>What is recorded and logged of each answer of the provider, with no provider and no database.</summary>
public class ChargeRequesterTests : IDisposable
{
    private static readonly FixedClock Clock = FixedClock.On(2030, 6, 10);
    private static readonly DateTime Now = Clock.GetUtcNow().UtcDateTime;

    private readonly FakeUnitOfWork _unitOfWork = new();

    public void Dispose() => _unitOfWork.Dispose();
    private readonly RecordingLogger<ChargeRequester> _log = new();

    private ChargeRequester Requester(ChargeAnswer answer) =>
        new(_unitOfWork, new ProviderThat(answer), new PaymentSettings(), Clock, _log);

    private static ClaimedCharge Claim(int attempts = 1) => new(Guid.NewGuid(), 21000, attempts, Now.AddSeconds(15));

    [Theory]
    [InlineData(ChargeOutcome.Accepted, "answered 201", "accepted", LogLevel.Information, "The provider accepted the charge of rental {0}: answered 201")]
    [InlineData(ChargeOutcome.RefusedForGood, "answered 422", "refused", LogLevel.Warning, "The provider refused the charge of rental {0} for good")]
    [InlineData(ChargeOutcome.RequestRefused, "answered 401", "failed", LogLevel.Error, "The charge of rental {0} was not accepted in attempt 3: answered 401")]
    [InlineData(ChargeOutcome.Failed, "answered 503", "failed", LogLevel.Warning, "The charge of rental {0} was not accepted in attempt 3: answered 503")]
    public async Task Each_answer_of_the_provider_is_recorded_and_logged_at_its_level(ChargeOutcome outcome, string detail, string recorded, LogLevel level, string line)
    {
        var claim = Claim(attempts: 3);

        await Requester(new ChargeAnswer(outcome, detail)).AskAsync(claim, TestContext.Current.CancellationToken);

        var record = Assert.Single(_unitOfWork.Payments.Recorded);
        Assert.Equal((recorded, claim.RentalId, outcome == ChargeOutcome.Accepted ? null : detail), (record.What, record.RentalId, record.Error));
        var entry = Assert.Single(_log.Entries);
        Assert.Equal((level, string.Format(CultureInfo.InvariantCulture, line, claim.RentalId)), (entry.Level, entry.Text));
    }

    private async Task<double> SecondsUntilTheNextAsync(ChargeOutcome outcome, int attempts)
    {
        await Requester(new ChargeAnswer(outcome, "answered")).AskAsync(Claim(attempts), TestContext.Current.CancellationToken);
        return (_unitOfWork.Payments.Recorded[^1].NextAttemptAt!.Value - Now).TotalSeconds;
    }

    [Theory]
    [InlineData(ChargeOutcome.Failed)]
    [InlineData(ChargeOutcome.RequestRefused)]
    public async Task The_wait_after_a_failure_doubles_from_five_seconds_to_five_minutes(ChargeOutcome outcome)
    {
        List<double> waits = [];
        for (var attempt = 1; attempt <= 8; attempt++) waits.Add(await SecondsUntilTheNextAsync(outcome, attempt));

        Assert.Equal([5, 10, 20, 40, 80, 160, 300, 300], waits);
    }

    [Fact]
    public async Task An_accepted_charge_is_asked_again_an_hour_later_and_a_failure_then_waits_five_seconds()
    {
        Assert.Equal(3600, await SecondsUntilTheNextAsync(ChargeOutcome.Accepted, attempts: 4));
        Assert.Equal(Now, _unitOfWork.Payments.Recorded[0].At);

        // The acceptance made the attempts 0, so the next claim counts the first
        Assert.Equal(5, await SecondsUntilTheNextAsync(ChargeOutcome.Failed, attempts: 1));
    }

    [Fact]
    public async Task A_claim_takes_a_batch_and_lasts_longer_than_a_request_may_take()
    {
        var due = Claim();
        _unitOfWork.Payments.Due.Enqueue([due]);

        var claimed = await Requester(new ChargeAnswer(ChargeOutcome.Accepted, "")).ClaimAsync(TestContext.Current.CancellationToken);

        Assert.Equal([due], claimed);
        Assert.Equal([(Now, Now.AddSeconds(15), 10)], _unitOfWork.Payments.Claims);
    }

    private sealed class ProviderThat(ChargeAnswer answer) : IPaymentProvider
    {
        public Task<ChargeAnswer> AskAsync(Guid rentalId, long amountInCents, CancellationToken cancellationToken) => Task.FromResult(answer);
    }
}
