using Microsoft.Extensions.Logging;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Application.Services;
using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>The one place that runs a use case and answers the refusals it expects (#280).</summary>
public class ExpectedRefusalTests
{
    private readonly RecordingLogger<ExpectedRefusalTests> _log = new();

    private Task<ApiResponse<bool>> RunAsync(Exception thrown, params ExpectedRefusal[] expected) =>
        ExpectedRefusal.HandledAsync<bool>(_log, expected, () => Task.FromException<ApiResponse<bool>>(thrown));

    private void AssertEntry(string text, Exception? exception)
    {
        var entry = Assert.Single(_log.Entries);
        Assert.Equal((LogLevel.Warning, text), (entry.Level, entry.Text));
        Assert.Same(exception, entry.Exception);
    }

    [Fact]
    public async Task The_answer_of_a_use_case_is_returned_as_it_is_and_nothing_is_written()
    {
        foreach (var answer in new[] { ApiResponse<bool>.SuccessResponse(true, "done"), ApiResponse<bool>.Refusal("no") })
        {
            Assert.Same(answer, await ExpectedRefusal.HandledAsync(_log, [], () => Task.FromResult(answer)));
        }

        Assert.Empty(_log.Entries);
    }

    [Fact]
    public async Task A_rule_that_refuses_is_answered_with_its_message_and_logged_without_the_exception()
    {
        var thrown = new InvalidDomainOperationException("no");

        var answer = await RunAsync(thrown, ExpectedRefusal.Rule<InvalidDomainOperationException>("Cannot: {Reason}"));

        Assert.Equal((ErrorKind.Refusal, "no"), (answer.Kind, Assert.Single(answer.Errors)));
        AssertEntry("Cannot: no", null);
    }

    [Fact]
    public async Task The_last_guard_of_the_database_is_answered_with_its_message_and_logged_with_the_exception()
    {
        var thrown = new BusinessRuleException("TEST", "no");

        var answer = await RunAsync(thrown, ExpectedRefusal.LastGuard("Cannot delete"));

        Assert.Equal((ErrorKind.Refusal, "no"), (answer.Kind, Assert.Single(answer.Errors)));
        AssertEntry("Cannot delete", thrown);
    }

    [Fact]
    public async Task A_conflict_is_answered_with_the_sentence_of_the_operation_and_logged_with_the_exception()
    {
        var thrown = new ConcurrencyConflictException("kept");

        var answer = await RunAsync(thrown, ExpectedRefusal.Conflict("Changed"));

        Assert.Equal((ErrorKind.Refusal, "Changed"), (answer.Kind, Assert.Single(answer.Errors)));
        AssertEntry("Conflict with another request", thrown);
    }

    [Fact]
    public async Task A_record_deleted_meanwhile_is_answered_not_found_and_logged_with_the_exception()
    {
        var thrown = new EntityNotFoundException("gone");

        var answer = await RunAsync(thrown, ExpectedRefusal.DeletedMeanwhile("Deleted meanwhile"));

        Assert.Equal((ErrorKind.NotFound, "gone"), (answer.Kind, Assert.Single(answer.Errors)));
        AssertEntry("Deleted meanwhile", thrown);
    }

    [Fact]
    public async Task A_refusal_that_is_not_in_the_list_leaves_as_it_is_and_writes_nothing()
    {
        var thrown = new ConcurrencyConflictException("kept");

        var left = await Assert.ThrowsAsync<ConcurrencyConflictException>(() => RunAsync(thrown, ExpectedRefusal.Rule<BusinessRuleException>()));

        Assert.Same(thrown, left);
        Assert.Empty(_log.Entries);
    }

    [Fact]
    public async Task An_exception_that_is_no_refusal_leaves_as_it_is_and_writes_nothing()
    {
        var thrown = new IOException("injected");

        var left = await Assert.ThrowsAsync<IOException>(() => RunAsync(thrown, ExpectedRefusal.Rule<BusinessRuleException>()));

        Assert.Same(thrown, left);
        Assert.Empty(_log.Entries);
    }
}
